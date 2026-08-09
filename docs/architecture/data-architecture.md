# Data architecture

**State:** Initial schema accepted; full model draft

## 1. Data ownership

| Data | System of record | Replicas/derivations |
| --- | --- | --- |
| Admin identities | Central SQL Server Identity schema | Authentication cookies/circuit state |
| Employees/sites/card assignments/terminals/policies | Central SQL Server | Site-scoped reader roster cache |
| Raw scans | Reader SQLite until acknowledged; central SQL Server after ingestion | Kiosk transient display, attendance projection |
| Attendance sessions | Central SQL Server derived projection | Reports/exports |
| Corrections/adjustments | Central SQL Server append-only | Recalculated attendance projection |
| Reader operational state | Reader SQLite/configuration | Central health summaries/logs |

## 2. Current central model

The `attendance` schema currently contains:

### RawScanEvents

| Field | Meaning |
| --- | --- |
| `Id` | Global event identifier and primary key. |
| `SiteId` | Site asserted/authorized for the terminal. |
| `TerminalId` | Origin terminal. |
| `TerminalSequence` | Strictly increasing per-terminal sequence. |
| `CardIdentifier` | Normalized card identifier; privacy/storage treatment is still open. |
| `EventType` | Domain event classification; currently only `CardPresented`. |
| `OccurredAt` | Device-reported timestamp with offset. |
| `DeviceUtcOffsetMinutes` | Preserved offset for audit/query. |
| `ReceivedAtUtc` | Central receipt time normalized to UTC. |

Uniqueness is enforced by primary key `Id` and `(TerminalId, TerminalSequence)`.

### AttendanceAdjustments

Stores adjustment ID, target ID, adjustment type, reason, actor, and creation time. The model is deliberately generic today; target typing, policy version, approval, and before/after payload are future schema work.

### Identity schema

ASP.NET Core Identity uses a separate `ApplicationDbContext` and its own migrations. Both contexts currently share the `Attendance` database.

## 3. Current reader model

### QueuedScanEvents

Contains event/site/terminal IDs, sequence, card identifier, occurrence time, string sync status, attempt count, last attempt time, and server reason. Indexes support idempotency and selecting pending events.

### CachedCardAssignments

Contains card identifier, employee/site IDs, display name, active flag, and roster version. This is a read-optimized replica, not authoritative employee/card history.

## 4. Target logical model

```mermaid
erDiagram
    SITE ||--o{ TERMINAL : contains
    SITE ||--o{ EMPLOYEE_SITE : authorizes
    EMPLOYEE ||--o{ EMPLOYEE_SITE : assigned
    EMPLOYEE ||--o{ CARD_ASSIGNMENT : receives
    CARD ||--o{ CARD_ASSIGNMENT : assigned_by_history
    TERMINAL ||--o{ RAW_SCAN_EVENT : produces
    SITE ||--o{ RAW_SCAN_EVENT : scopes
    RAW_SCAN_EVENT ||--o{ ATTENDANCE_SESSION_EVENT : contributes
    ATTENDANCE_SESSION ||--o{ ATTENDANCE_SESSION_EVENT : derived_from
    ATTENDANCE_POLICY ||--o{ ATTENDANCE_SESSION : evaluated_with
    ATTENDANCE_SESSION ||--o{ ATTENDANCE_ADJUSTMENT : corrected_by
    EMPLOYEE ||--o{ ATTENDANCE_SESSION : owns

    SITE {
      guid Id PK
      string Name
      string TimeZoneId
      bool IsActive
    }
    TERMINAL {
      guid Id PK
      guid SiteId FK
      string Name
      string CredentialState
      long LastAcceptedSequence
    }
    RAW_SCAN_EVENT {
      guid Id PK
      guid TerminalId FK
      long TerminalSequence UK
      datetimeoffset OccurredAt
      datetimeoffset ReceivedAtUtc
      string CardIdentifier
    }
    ATTENDANCE_SESSION {
      guid Id PK
      guid EmployeeId FK
      datetimeoffset StartUtc
      datetimeoffset EndUtc
      string Status
      string PolicyVersion
    }
    ATTENDANCE_ADJUSTMENT {
      guid Id PK
      guid TargetId FK
      string Type
      string Reason
      string CreatedBy
      datetimeoffset CreatedAtUtc
    }
```

Names and exact tables remain draft until feature implementation.

## 5. Identifiers and ordering

- Use UUID/GUID event IDs generated locally before persistence.
- `TerminalSequence` is monotonic per terminal and allocated transactionally in SQLite.
- Do not infer authoritative global ordering from device timestamps.
- Central `ReceivedAtUtc` provides receipt order but can differ from occurrence order after outages.
- Site time zone is an IANA/Windows compatibility decision; persist the stable selected identifier with policy.

## 6. Immutability and projection

Application permissions must not expose update/delete operations for raw scans. Any administrative annotation or correction creates a new audit/adjustment record. Attendance sessions are projections and may be rebuilt or superseded when inputs or approved policy versions change.

Projection provenance should include:

- Input raw event IDs.
- Adjustment IDs.
- Attendance policy ID/version.
- Projection algorithm version.
- Calculated-at UTC time.
- Exception codes.

## 7. Card identifier handling

The current schema stores normalized card identifiers directly. Before production, decide:

- Whether exact lookup requires deterministic keyed hashing.
- Whether vendor-specific identifiers need type/prefix metadata.
- UI masking convention.
- Key rotation and reindexing behavior if hashing is used.
- Whether stronger cards supply application data instead of public UID.

Regardless of representation, logs should use a short non-reversible correlation value rather than the full identifier.

## 8. Retention and deletion

Retention is not yet approved. Define separate periods for:

- Central raw scans.
- Derived attendance and adjustments.
- Security/administrative audit.
- Reader acknowledged events.
- Reader pending/conflict events.
- Reader roster cache.
- Logs and exports.

Never delete unsynchronized events due only to age. Employee privacy deletion must account for statutory attendance/audit retention and may require pseudonymization rather than raw evidence deletion.

## 9. Schema evolution

- Central migrations are generated in `Attendance.Infrastructure.SqlServer` and `Attendance.Server` (Identity).
- Generate and review idempotent SQL scripts under `database/sql` for release.
- Apply both migration histories as an explicit deployment step before switching application traffic.
- Reader migrations run at service startup and therefore require forward/backward compatibility and queued-event preservation tests.
- Contract evolution must precede schema changes that older readers cannot tolerate.

## 10. Backup and recovery

- SQL Server backup/restore policy and recovery objectives remain open.
- Reader SQLite is operationally important while events are pending. Installer upgrades must preserve it.
- SQLite backup must use a consistent online-backup/checkpoint strategy, not arbitrary file copy during writes.
- Recovery tooling must never reset terminal sequence below the central accepted high-water mark.
