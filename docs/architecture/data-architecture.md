# Data architecture

**State:** Central/reader MVP schema implemented; production retention, privacy, and recovery qualification pending
**Last reviewed:** 2026-08-10

## 1. Data ownership

| Data | System of record | Replicas/derivations |
| --- | --- | --- |
| Admin identities/roles | Central SQL Server Identity schema (`ApplicationDbContext`) | Cookies/circuit state |
| Employees, sites, site assignments, card assignments, terminals, credentials, policies | Central SQL Server (`AttendanceDbContext`) | Site-scoped reader roster cache |
| Raw scans | Reader SQLite until a terminal outcome is durably applied; central SQL Server after accepted ingestion | Kiosk transient feedback; attendance projections |
| Attendance sessions/exceptions | Central SQL Server derived projection | Admin queries/exports |
| Manual attendance entries/corrections/audit | Central SQL Server append-only records | Projection/session views |
| Reader sequence, pending queues, roster cache, sync attempts | Reader SQLite/configuration | Central terminal sequence/last-seen summaries |

The browser never owns the authoritative pending queue or terminal secret.

## 2. Central model and migration history

`AttendanceDbContext` uses schema `attendance` and the following committed migrations:

- `20260809141326_InitialAttendanceSchema` creates raw scans and generic adjustments.
- `20260809152715_CentralAttendanceMvp` adds employees, sites, effective employee/site assignments, effective card assignments, terminals, terminal credentials, policies, sessions, session events, exceptions, manual entries, audit entries, and roster changes, plus raw-scan foreign keys.
- `20260809153116_ProjectionWorkQueue` adds `AttendanceProjectionWorkItems` keyed by raw scan ID.
- `20260809162610_CentralPolicyCorrectionsProjectionDurability` adds policy activation metadata, append-only correction relationships/payloads, and projection lease/next-attempt fields used by the hosted worker.

`ApplicationDbContext` has its own Identity history and `20260809152744_LinkEmployeeToApplicationUser` employee-link migration. Both histories share the configured SQL Server database and must be applied explicitly. Generated idempotent scripts are `database/sql/attendance.sql` and `database/sql/identity.sql`; they have not been validated against a production SQL Server edition.

### Core tables

| Table | Important fields and invariants |
| --- | --- |
| `RawScanEvents` | Immutable event ID, site/terminal, positive terminal sequence, normalized card identifier, string event type, occurrence timestamp with device offset, central receipt UTC. Unique `(TerminalId, TerminalSequence)` and primary `Id`. |
| `AttendanceAdjustments` | Append-only generic target/type/reason/actor/time record with structured payload and reversal/supersession links; corrections are idempotent and never update raw scans. |
| `Employees` | Unique employee number, display name, active flag, UTC created/updated. |
| `Sites` | Unique name, time-zone identifier, active flag, UTC created/updated. |
| `EmployeeSiteAssignments` | Effective-dated employee/site authorization range. |
| `CardAssignments` | Normalized card identifier, employee/site, effective range, assigning actor/time. Overlap is rejected by the service (relational overlap constraint is not present). |
| `Terminals` | Site binding, active/credential state, last accepted sequence, last-seen UTC. |
| `TerminalCredentials` | Unique SHA-256 hash, terminal binding, active/revoked state and times. Plaintext is returned only on issue. |
| `AttendancePolicies` | Site/version, automatic-toggle or explicit-actions mode, duplicate window, active flag, and optional activation actor/time. Draft versions may be edited before activation; activated versions are immutable and site activation retires the prior active version. |
| `AttendanceSessions` | Employee/site, open/completed/exception status, start/end UTC, policy/version, calculated UTC, source, optional exception. |
| `AttendanceSessionEvents` | One raw scan or manual-entry provenance link per session event. Unique filtered links prevent reusing an input. |
| `AttendanceExceptions` | Raw-scan or employee reference, site, code/details, created UTC, resolved flag. Resolution workflow is not implemented. |
| `ManualAttendanceEntries` | Stable client ID, employee/site/action, occurrence UTC, reason, source, actor and created UTC. Service is idempotent by ID/content. |
| `AuditEntries` | Actor/action/entity/reason/data JSON and created UTC for administrative/manual operations. |
| `RosterChanges` | Site, assignment, upsert/tombstone kind, monotonic sequence and changed UTC; sequence is the cursor source. |
| `AttendanceProjectionWorkItems` | Raw-scan key, pending/completed/failed status, attempts, error code, queued/attempted/processed UTC, next-attempt UTC, lease ID, and lease expiry for durable retry/reconciliation. |

Raw scans and attendance evidence are not updated/deleted by current use cases. Corrections append adjustment/reversal/supersession rows and audits; projections and exceptions can be deterministically recalculated by scoped rebuilds.

## 3. Reader SQLite model

`ReaderDbContext` migrations are `20260809141329_InitialReaderSchema` and `20260809152744_ReaderQueueAndRoster`. The reader migration runs at service startup and must preserve unsynchronized rows.

| Table | Purpose |
| --- | --- |
| `QueuedScanEvents` | Event/site/terminal IDs, durable sequence, normalized card, event/reader/technology, occurrence/offset, sync status, attempts, next attempt, lease, and server reason. Unique `(TerminalId, TerminalSequence)`. |
| `QueuedManualAttendances` | Stable manual ID, employee/site/action/time/reason/source, sync status, attempts/lease/backoff, central record/reason. |
| `TerminalSequenceStates` | Next sequence per terminal; transactionally advanced with scan insert. |
| `CachedCardAssignments` | Card-keyed active display replica with assignment/employee/site, effective bounds, roster version. |
| `RosterStates` | Site cursor/version, generation/refresh/expiry metadata. |

The queue repository leases ordered rows, reclaims expired leases, and retains terminal outcomes. It does not purge pending/conflict rows automatically. SQLite file location is relative to a configured development LocalAppData or non-development CommonAppData root unless deployment overrides it.

## 4. Logical relationships

```mermaid
erDiagram
    SITE ||--o{ TERMINAL : contains
    SITE ||--o{ EMPLOYEE_SITE_ASSIGNMENT : authorizes
    EMPLOYEE ||--o{ EMPLOYEE_SITE_ASSIGNMENT : assigned
    EMPLOYEE ||--o{ CARD_ASSIGNMENT : receives
    SITE ||--o{ CARD_ASSIGNMENT : scopes
    TERMINAL ||--o{ RAW_SCAN_EVENT : produces
    SITE ||--o{ RAW_SCAN_EVENT : scopes
    RAW_SCAN_EVENT ||--o| ATTENDANCE_PROJECTION_WORK_ITEM : queues
    RAW_SCAN_EVENT ||--o{ ATTENDANCE_SESSION_EVENT : contributes
    MANUAL_ATTENDANCE_ENTRY ||--o{ ATTENDANCE_SESSION_EVENT : contributes
    ATTENDANCE_SESSION ||--o{ ATTENDANCE_SESSION_EVENT : contains
    EMPLOYEE ||--o{ ATTENDANCE_SESSION : owns
    SITE ||--o{ ATTENDANCE_SESSION : scopes
    ATTENDANCE_POLICY ||--o{ ATTENDANCE_SESSION : evaluates
    SITE ||--o{ ROSTER_CHANGE : versions
    CARD_ASSIGNMENT ||--o{ ROSTER_CHANGE : changes
```

Foreign keys use restrictive deletes for historical evidence; session-event and projection-work-item links cascade only with their owning projection/session where configured.

## 5. Identifiers, timestamps, and ordering

- Event IDs are GUIDs generated before local persistence.
- Terminal sequence is monotonic per terminal and allocated transactionally in SQLite; central uniqueness is `(TerminalId, TerminalSequence)`.
- `OccurredAt` preserves the device offset; `ReceivedAtUtc`, `CreatedAtUtc`, and calculated/projection times are UTC instants.
- Central receipt order is not event occurrence order; delayed offline events can arrive out of order.
- Site time zones are stored as selected identifiers; cross-platform IANA/Windows support remains an operational decision.

## 6. Immutability and projection provenance

Accepted raw events remain append-only. Central ingestion creates a projection work item; derivation links a raw event or manual entry to a session and records policy/version, source, calculated UTC, and exception code. The hosted reconciler retries pending/failed work without mutating raw evidence. Corrections append an adjustment/manual record and trigger a scoped deterministic projection rebuild; raw evidence and prior adjustment history remain unchanged.

## 7. Card identifier handling

Current central and reader schemas store normalized identifiers directly (up to 128 characters); kiosk/event displays mask identifiers and names. Before production decide deterministic keyed hashing versus exact storage, card technology/prefix metadata, UI masking, key rotation/reindexing, stronger application-card data, and retention. Logs must use event/terminal IDs or non-reversible short correlations and never full card IDs.

## 8. Retention, privacy, and deletion

Retention periods are not approved. Define separate periods for central raw scans, sessions/exceptions/adjustments/audit, acknowledged reader rows, pending/conflict rows, roster cache, logs, and exports. Never delete unsynchronized evidence only because it is old. Privacy deletion must account for statutory attendance/audit obligations and may require pseudonymization.

## 9. Schema evolution and recovery

- Generate an EF migration for every central/reader schema change; do not hand-edit snapshots.
- Regenerate/review both central idempotent SQL scripts and apply Identity/attendance histories explicitly.
- Reader startup migrations need fresh/upgrade fixtures containing pending scans/manual rows and roster state; the current unit fixture covers pending scan preservation only.
- SQLite backups must use a consistent online/checkpoint strategy. Recovery must not reset terminal sequence below the central accepted high-water mark.
- Backup/restore RPO/RTO, SQL Server support matrix, and migration rollback/forward-fix policy remain open.
