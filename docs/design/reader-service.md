# Reader service design

**State:** Development vertical slice implemented; production hardware and security controls pending
**Last reviewed:** 2026-08-10

## 1. Responsibilities

`Attendance.Reader.Worker` is the local mediator between a card-reader adapter, kiosk, SQLite, and the central server. It:

- runs as a Windows-service-compatible ASP.NET Core host;
- converts adapter observations into durable local events;
- allocates terminal sequences and owns scan/manual queues and roster cache;
- publishes committed card outcomes over SignalR;
- synchronizes scans, manual entries, and roster changes;
- exposes safe loopback status and operator actions.

It does not own authoritative employee/card history or final central attendance policy.

## 2. Implemented components

| Component | Current implementation |
| --- | --- |
| Reader adapter | `ICardReader` with `SimulatedCardReader` (`CardReader:Mode=Test`), `NoOpCardReader` (`None`), and `UnavailablePcscReader` (`Pcsc`). PC/SC currently reports disconnected until a model/library is qualified. |
| Scan recorder | `ScanRecorder` normalizes identifiers, validates terminal configuration, applies a reader/identifier/time duplicate window, transactionally updates `TerminalSequenceStates` and inserts `QueuedScanEvents`, then publishes `CardPresentedMessage`. |
| Queue repository | `ReaderQueueRepository` leases ordered scans/manual entries, persists attempts/next-attempt/lease expiry, reclaims expired leases, applies accepted/duplicate/rejected/conflict outcomes, and reports queue age/count. |
| Synchronization workers | `ScanEventsSyncWorker`, `ManualAttendanceSyncWorker`, and `RosterSyncWorker` use typed HTTP clients, bounded batches, retry/backoff, and `ReaderSyncHealth`. |
| Roster cache | `ReaderRosterRepository` applies full snapshots or cursor deltas/tombstones in a SQLite transaction, stores cursor/version/expiry, searches active assignments, and resolves a card for local feedback. |
| Local API | `GET /health/live`; `/api/v1/reader/status`, `/roster`, `/roster/sync`, `/manual-attendance` (alias `/manual-entry`), and `/test/cards`. Middleware rejects non-loopback/disallowed hosts and origins; API/SignalR paths share an optional pairing-token filter. |
| Event stream | SignalR `/hubs/card-events`, event name `cardPresented`, schema version `1`; publisher broadcasts after local commit. Client audience pairing is not yet restricted. |
| Health | `ReaderStatusService` reports `ReadyToRecord`, storage writable, reader state, queue counts/age, central sync state, roster state/cursor/expiry, protocol version, and generation time. `/health/live` is liveness only. |

## 3. Card reader abstraction

```csharp
public interface ICardReader
{
    string Name { get; }
    ReaderConnectionState ConnectionState { get; }
    IAsyncEnumerable<CardObservation> WatchAsync(CancellationToken cancellationToken);
}
```

`CardObservation` carries the card identifier, adapter reader name, observed timestamp with offset, card technology, and optional reader instance ID. No vendor/PC/SC types cross this boundary. The test adapter exposes `SimulateCardAsync` through DI and the local test-card route; it uses a bounded channel and deterministic observations for development/tests.

The PC/SC project currently contains an explicit unavailable implementation. A production adapter, supported reader list, reconnect behavior, and driver/library license are blocked on OD-02.

## 4. Scan transaction and publication

`ScanRecorder.RecordObservationAsync`:

1. normalizes and validates the identifier and configured terminal/site;
2. suppresses a duplicate observation from the same reader/card inside the configured window;
3. opens a SQLite transaction, loads/creates durable sequence state, increments the next sequence, and inserts a pending event;
4. commits before recording the duplicate key or publishing;
5. resolves a local roster assignment and sends a masked `CardPresentedMessage` with `IsStoredLocally=true`.

Storage failure returns a failure result and never publishes a recorded message. The terminal sequence is not an in-memory counter, but write serialization and SQLite crash/disk/busy behavior still need production tests.

Manual kiosk entries follow the same local write gate into `QueuedManualAttendances`; they carry a stable local ID, employee/site/action/reason, and are uploaded independently.

## 5. Duplicate observation

The current `DuplicateObservationPolicy` keys reader name plus normalized card identifier and compares observed UTC times inside `CardReader:DuplicateObservationWindow` (default two seconds). A key is recorded only after the SQLite event transaction commits, so a failed commit can be retried. Suppressed observations are not raw evidence. Central attendance derivation applies its own site policy duplicate window; these two policies require an approved relationship and per-site override decision.

## 6. Queue leasing and synchronization

- One worker loop per queue/database is registered by default.
- Scans are ordered by terminal sequence; manual entries by occurrence time.
- Leases have an expiry and are reclaimed on the next scan-sync iteration.
- Retryable transport failures (timeouts, 408, 429, 5xx) return rows to pending with a backoff/`Retry-After`; terminal outcomes are persisted and not retried automatically.
- Central processing is at least once and idempotent by event ID and terminal sequence.
- Local outcome updates and crash recovery need fault-injection tests; no automatic purge of pending rows exists.

## 7. Roster synchronization

The reader sends its configured terminal ID and current cursor to `GET /api/v1/sync/roster`. The server returns a full snapshot when no/invalid cursor is supplied, or ordered upserts/tombstones after a numeric site cursor. The repository validates terminal/site identity and card/employee identifiers, updates active assignments and state metadata in one SQLite transaction, and only then advances the cursor. Refresh runs every 15 minutes by default and can be requested through `POST /api/v1/reader/roster/sync`.

The local `/api/v1/reader/roster?search=&limit=` route returns active assignment display data for the kiosk. The cache is a read-optimized replica; it is not the central source of truth.

## 8. Local API and pairing

The host validates every configured `Urls` value as loopback and exposes HTTP by default at `http://127.0.0.1:47621`. Middleware rejects requests whose Host is not in the local allowlist or whose Origin is not an exact configured origin; CORS uses the same canonical origin set. If `LocalApi:PairingToken` is configured, `/api/v1/reader` and `/hubs/card-events` require `X-Reader-Pairing-Token`; appsettings currently leaves it unset and the kiosk client does not send it. Short-lived pairing/session credentials, SignalR audience restriction, request limits, and loopback HTTPS/certificate trust are not complete. State-changing test/manual routes must not be exposed beyond an explicitly paired kiosk in production.

## 9. Configuration sections

Typed, startup-validated sections are `Storage`, `Terminal`, `CardReader`, `LocalApi`, `RemoteServer`, and `Logging`; `Urls` is separately checked for loopback. `Storage:DatabaseFile` must be relative and cannot traverse parents. `TerminalId` and `SiteId` are required. Card-reader mode is `None`, `Test`, or `Pcsc`. Remote URL, batch size, timeout, and lease limits are bounded. Terminal credentials must move out of ordinary appsettings before staging.

## 10. Windows service and files

- Service display name: `Attendance Card Reader`; NSIS service key: `AttendanceCardReader`.
- Development data root defaults to LocalAppData; non-development defaults to CommonApplicationData. The checked-in `Storage:DatabaseFile` is `Attendance/reader.db`.
- The installer currently creates an automatic LocalSystem service and removes only its Program Files directory on uninstall; service recovery, restrictive ACLs, signing, config/enrollment, and rollback remain open.

## 11. Health model

Liveness (`/health/live`) proves the host responds. `ReaderStatusService.ReadyToRecord` additionally requires a writable SQLite connection and a connected adapter. Central reachability, queue backlog, and roster freshness are reported as separate degraded dimensions; a central outage does not by itself block local capture while SQLite and the reader are ready. Credential state is not currently included in the status snapshot.

## 12. Required tests before production

- Qualified adapter disconnect/reconnect, cancellation, and card technology mapping.
- Parallel observations, SQLite busy/full, service crash/restart, sequence high-water recovery, and publish-after-commit ordering.
- Lease expiry/reclamation and crash after central commit before local outcome update.
- Roster full/delta/tombstone/expiry transaction failures and queue preservation.
- Origin/Host/pairing/loopback binding and SignalR audience tests.
- API credential, site-bound manual entry, payload limits, idempotency, conflict, and retry tests.
- NSIS install/upgrade/uninstall, service recovery, ACL, and signed-artifact tests.
