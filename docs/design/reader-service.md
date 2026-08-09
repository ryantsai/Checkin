# Reader service design

**State:** Target design; host/schema/API shell implemented

## 1. Responsibilities

`Attendance.Reader.Worker` is the trusted local mediator between hardware, kiosk, and central server. It:

- Runs as a Windows Service.
- Discovers and monitors the configured reader.
- Converts hardware observations into durable local events.
- Allocates terminal sequence numbers.
- Owns the SQLite pending queue and roster cache.
- Publishes committed local results to paired kiosk clients.
- Synchronizes events and roster with the central server.
- Exposes actionable local health without exposing secrets/PII.

It does not derive final attendance sessions or host administrative business workflows.

## 2. Internal components

| Component | Responsibility |
| --- | --- |
| Reader adapter | Reader discovery, reconnect, card observation, canonical raw bytes/type. |
| Scan recorder | Validate/normalize, duplicate policy, transactionally sequence and insert. |
| Local event publisher | Publish only after commit; maintain reconnect snapshot/recent outcomes. |
| Queue repository | Lease/select batches and persist outcomes/attempt scheduling. |
| Sync worker | Typed HTTP client, terminal auth, retry/backoff, response handling. |
| Roster worker | Cursor/snapshot download and transactional activation. |
| Health service | Aggregate service, DB, reader, credential, central, queue, and roster state. |
| Local API/pairing | Loopback status, pairing, version, SignalR stream. |

## 3. Card reader abstraction

Current interface:

```csharp
public interface ICardReader
{
    string Name { get; }
    IAsyncEnumerable<CardObservation> WatchAsync(CancellationToken cancellationToken);
}
```

Before production, the adapter contract may need structured card technology, reader identifier, raw/canonical identifiers, reader state events, and diagnostics. Avoid exposing vendor objects above the adapter boundary.

Provide two implementations:

- Qualified PC/SC/vendor adapter.
- Deterministic simulated adapter controllable in development/tests.

## 4. Scan transaction

One SQLite transaction should:

1. Load/update durable terminal sequence state.
2. Insert the normalized queued event with `Pending` status.
3. Commit.

Only after commit may the service publish `IsStoredLocally=true`. If commit fails, kiosk gets a blocking storage failure and the service logs safe correlation information.

Sequence allocation must not rely on in-memory counters. Restoring SQLite must not cause sequence reuse below the central high-water mark.

## 5. Duplicate observation

Reader bounce and deliberate repeated taps are distinct from network re-delivery. The approved policy must define:

- Key: normalized card + reader + time window.
- Whether suppressed observations are still raw evidence.
- Whether unknown cards use the same window.
- UI behavior and metrics.
- Site override rules.

Implement this as a testable policy using `TimeProvider`, not ad hoc delay logic in the adapter callback.

## 6. Queue leasing and concurrency

- One sync loop per local database by default.
- Select ordered eligible rows in bounded batches.
- Mark with lease ID/expiry transactionally.
- Reclaim expired leases after crash.
- Apply all results idempotently; terminal outcomes are not retried automatically.
- Use async database/HTTP calls and honor cancellation.

SQLite configuration should explicitly set busy timeout and journal/synchronous modes after durability/performance qualification. Do not weaken durability solely for throughput.

## 7. Local API

The service uses `Microsoft.NET.Sdk.Web` so it can host minimal HTTP endpoints and SignalR while remaining Windows-service compatible.

Rules:

- Bind loopback only.
- Validate Host and Origin.
- Require pairing/session authorization for production event/status details.
- Apply request limits and avoid state-changing anonymous routes.
- Version routes/messages.
- Return safe structured status rather than raw exceptions/configuration.

## 8. Configuration

Current sections are `Urls`, `Storage`, `LocalApi`, `CardReader`, `RemoteServer`, and `Logging`. Move to validated typed options. Terminal identity and secrets must be stored separately from ordinary appsettings before production.

## 9. Windows service and files

- Current service name: `Attendance Card Reader`; NSIS service key: `AttendanceCardReader`.
- Production data root under common application data.
- Installer must create restrictive ACLs, preserve the data directory, and install signed binaries/configuration.
- Service recovery actions, delayed automatic start, shutdown timeout, and update rollback remain to be defined.
- LocalSystem is current accepted scaffold but requires least-privilege review.

## 10. Health model

### Liveness

Process/event loop responds. It should not fail because the central network or reader is temporarily unavailable.

### Readiness

Ready to record requires SQLite writable, sequence state valid, compatible schema, and configured reader connected. Central synchronization and roster freshness are separate degraded dimensions.

Expose safe fields such as:

- Service/protocol/software version.
- Reader connected/name category.
- Database writable/schema version.
- Pending count/oldest age/conflict count.
- Last successful sync/roster refresh.
- Credential state and central reachability category.

## 11. Current implementation delta

Implemented: Windows service host integration, loopback URL, allowed-origin configuration, SQLite context/migration/startup migration, status/liveness endpoints, SignalR hub, no-op reader. Not implemented: components in sections 2–10 beyond shells, terminal sequence persistence, pairing/auth, real PC/SC, queue workflow, sync/roster workers, rich readiness, service recovery/signing/update.

## 12. Required tests

- Adapter disconnect/reconnect and cancellation.
- Atomic sequence+insert, parallel observations, disk/full/busy failures.
- Publish-after-commit ordering.
- Crash after server commit and before local outcome commit.
- Lease expiry/reclamation.
- Large backlog and bounded memory.
- Reader/DB/credential/central health matrix.
- Origin/pairing/loopback binding.
- Migration upgrade with pending/conflict events.
- NSIS install/upgrade/uninstall and service recovery.
