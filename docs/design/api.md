# Central API design

**State:** Version-1 MVP routes implemented; production credential transport, limits, and boundary tests pending
**Last reviewed:** 2026-08-10

## 1. Conventions

- Base path is `/api/v1`.
- DTOs live in `Attendance.Contracts`; persistence entities never cross the API boundary.
- Successful synchronization returns typed JSON outcomes; malformed/auth/system failures use Problem Details.
- ASP.NET Core web JSON currently serializes enum outcomes using their numeric wire values (`Accepted=1`, `Duplicate=2`, `Rejected=3`, `Conflict=4`). A future string-enum change is breaking and needs a versioned contract decision.
- Central `Attendance:ScanIngestion` currently supports schema version `1`, max batch `100`, and a seven-day timestamp skew.

## 2. Implemented routes

| Method/path | Authentication | Purpose | Current state |
| --- | --- | --- | --- |
| `POST /api/v1/sync/scan-events` | `X-Terminal-Credential`; body `terminalId` is checked against the credential | Validate and ingest a bounded scan batch | Implemented |
| `GET /api/v1/sync/roster?cursor=` | `X-Terminal-Id` and `X-Terminal-Credential` | Return full snapshot or numeric site cursor delta | Implemented |
| `POST /api/v1/manual-attendance-entries` | Admin cookie + `CreateCorrection`, or terminal headers/site binding | Idempotent central manual entry | Implemented |
| `POST /api/v1/attendance/projections/reconcile?limit=` | `ReconcileAttendance` policy (Administrator / Attendance manager) + antiforgery | Retry pending/failed raw-event projection work | Implemented |
| `POST /api/v1/attendance/projections/rebuild` | `ReconcileAttendance` + antiforgery | Deterministic scoped employee/site/date or projection-key rebuild | Implemented |
| `GET/POST /api/v1/sites/{siteId}/attendance-policies` | `ViewAttendance` / `ManageSites` | List or create policy versions (draft or active) | Implemented |
| `POST /api/v1/attendance-policies/{policyId}/activate` | `ManageSites` + antiforgery | Activate immutable policy version and retire prior active version | Implemented |
| `GET /api/v1/attendance/corrections/{targetType}/{targetId}` | `ViewAttendance` | List effective append-only corrections | Implemented |
| `POST /api/v1/attendance/corrections` | `CreateCorrection` + antiforgery | Append audited correction with mandatory reason | Implemented |
| `POST /api/v1/attendance/corrections/{adjustmentId}/reverse` | `CreateCorrection` + antiforgery | Append audited reversal/supersession without editing raw evidence | Implemented |
| `GET /api/v1/employees?search=&includeInactive=&limit=` | `ManagePeople` | Search employees | Implemented |
| `POST /api/v1/employees` | `ManagePeople` | Create employee and audit row | Implemented |
| `GET /api/v1/sites?includeInactive=` | `ViewAttendance` | List sites | Implemented |
| `POST /api/v1/sites` | `ManageSites` | Create site and version-1 automatic-toggle policy | Implemented |
| `POST /api/v1/terminals` | `ManageSites` | Register terminal/site binding | Implemented |
| `POST /api/v1/terminals/{terminalId}/credentials` | `ManageSites` | Revoke active credential(s), issue one new plaintext credential | Implemented |
| `DELETE /api/v1/terminals/{terminalId}/credentials` | `ManageSites` | Revoke terminal credentials | Implemented |
| `POST /api/v1/card-assignments` | `ManagePeople` | Create effective-dated card assignment and roster change | Implemented |
| `GET /health/live` | Anonymous | Host liveness | Implemented |

The terminal synchronization routes are `AllowAnonymous` at ASP.NET endpoint mapping so a terminal can authenticate without a cookie redirect; the custom credential validator remains mandatory. Policy/correction/rebuild routes require admin cookie policies plus antiforgery. The API does not yet expose enrollment-code completion, terminal configuration, health-report, list-terminal, card-assignment history/end, or export routes.

## 3. Scan synchronization contract

`SyncScanEventsRequest`:

```json
{
  "schemaVersion": 1,
  "terminalId": "7e548c7f-7419-48b9-a5d0-e831cb109a76",
  "events": [
    {
      "eventId": "663e79f8-d36d-449d-bf7a-668abce0d7c2",
      "siteId": "d33dc6e0-b54a-4cb1-af50-bc2a4101952a",
      "terminalId": "7e548c7f-7419-48b9-a5d0-e831cb109a76",
      "terminalSequence": 42,
      "cardIdentifier": "04A1B2C3",
      "eventType": "CardPresented",
      "occurredAt": "2026-08-09T08:43:12+08:00",
      "deviceUtcOffsetMinutes": 480
    }
  ]
}
```

For each event the server checks body terminal/site identity, positive IDs/sequence, supported event type, exact offset agreement, timestamp bounds, and normalized card format. It looks up both `EventId` and `(TerminalId, TerminalSequence)` under unique database constraints:

- no existing key: insert immutable raw event and projection work item, return `Accepted`;
- same canonical immutable fields: return `Duplicate`;
- either key with different canonical fields: return `Conflict` with `idempotency_conflict` and never overwrite;
- invalid/unauthorized event: return `Rejected` with a stable reason code.

The entire accepted batch is persisted in one relational transaction; a concurrent unique-write failure is rechecked to return duplicate/conflict outcomes where possible. Projection derivation is attempted after commit and can be retried from the work queue.

`SyncScanEventsResponse` contains `schemaVersion`, one result per submitted event, and the optional `nextRosterCursor` (currently null):

```json
{
  "schemaVersion": 1,
  "results": [
    { "eventId": "663e79f8-d36d-449d-bf7a-668abce0d7c2", "outcome": 1, "reasonCode": null }
  ],
  "nextRosterCursor": null
}
```

## 4. Roster contract

`GET /api/v1/sync/roster` validates terminal activity/credential state and returns `RosterSyncResponse` with schema version, terminal/site IDs, numeric cursor, `fullSnapshot`, generation time, effective assignments, tombstones, and an expiry (currently 24 hours). No or invalid cursor yields a full snapshot; a valid cursor returns ordered `RosterChanges` after that sequence. The reader validates identity/card shape and applies rows/tombstones transactionally before advancing its local cursor.

The endpoint must never accept a site chosen by the client; site comes from the credential-bound terminal. Reader credentials are sent in `X-Terminal-Credential` and terminal ID in `X-Terminal-Id`.

## 5. Manual attendance contract

`ManualAttendanceEntryRequest` carries a stable client `manualEntryId`, employee/site IDs, `CheckIn`/`CheckOut`, occurrence time, reason, and `Source="Manual"`. Existing identical ID/content returns `Duplicate`; reuse with different content returns `idempotency_conflict`. The server requires an active employee/site and effective employee-site assignment, writes an append-only manual row plus audit row, then derives a session or exception. Terminal submissions must match the credential's site; admin submissions require `CreateCorrection`.

The reader's local `/api/v1/reader/manual-attendance` payload is intentionally smaller (`employeeId`, action, occurrence, reason). The worker supplies its configured site and later posts the shared central contract.

### 5.1 Append-only correction contract

`AttendanceCorrectionRequest` requires a stable adjustment ID, typed target, correction type, structured payload, actor, and non-empty reason. The service appends an `AttendanceAdjustment` and audit row; changing an existing correction is represented by a superseding adjustment, and undo is represented by a reversal adjustment. `AttendanceReversalRequest` is idempotent and rejects a target that is already reversed. Raw scan rows are never updated or deleted. `AttendanceProjectionRebuildRequest` accepts optional employee/site/date bounds or a projection key and queues deterministic replay of raw/manual inputs.

## 6. Terminal credentials

`POST /api/v1/terminals/{id}/credentials` generates 32 random bytes, returns the base64 plaintext once, stores only a SHA-256 hash, revokes prior active credentials, and audits issuance. `DELETE` revokes active credentials and marks the terminal revoked. Synchronization validation checks hash/state, terminal activity, and terminal credential state before processing. The `X-Terminal-Credential` header is a provisional MVP transport: use TLS, protected terminal configuration, rate limits, rotation/revocation tests, and a separately approved enrollment/pairing design before production. The current body terminal ID remains a consistency assertion; production credential binding should be the authoritative identity source.

## 7. HTTP errors and limits

Current behavior includes `401` for missing/invalid terminal credential, `403` for terminal/site mismatch on manual entry, `400` Problem Details for invalid scan shape, and `404` for unavailable roster. Retryable HTTP statuses are expected to be `408`, `429`, and `5xx`; clients use bounded backoff and `Retry-After`. Explicit global request-size/rate limits, correlation IDs, OpenAPI, and structured API error tests are not yet implemented.

Never redirect terminal failures to Identity HTML. Do not log card identifiers, credentials, full payloads, or employee records.

## 8. Required verification

- Contract serialization/golden tests including numeric enum compatibility.
- Authentication-negative, missing/invalid/revoked credential, cross-site, batch-limit, timestamp/offset, and schema-version tests.
- Concurrent duplicate/conflict requests by event ID and terminal sequence.
- Retry after timeout after central commit; local outcome durability and lease recovery.
- Roster cursor/full/delta/tombstone/expiry transaction tests.
- Manual-entry admin versus terminal authorization/idempotency tests.
- OpenAPI snapshot and backward-compatible contract/version rollout tests.
