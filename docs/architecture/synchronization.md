# Synchronization architecture

**State:** Accepted protocol principles; implementation draft

## 1. Guarantees

- Local commit precedes kiosk recorded acknowledgment.
- Delivery is at least once.
- Central ingestion is idempotent.
- Batches are bounded and outcomes are per event.
- Pending events are retained until a terminal outcome is durably recorded.
- Roster synchronization cannot damage the event queue.

Exactly-once network delivery is not assumed.

## 2. Event state machine

```mermaid
stateDiagram-v2
    [*] --> Pending: SQLite commit
    Pending --> InFlight: Selected for batch
    InFlight --> Accepted: Server accepted
    InFlight --> Duplicate: Already stored identically
    InFlight --> Rejected: Terminal business rejection
    InFlight --> Conflict: Idempotency mismatch
    InFlight --> Pending: Retryable network/server failure
    Accepted --> [*]
    Duplicate --> [*]
    Rejected --> Attention
    Conflict --> Attention
```

The current SQLite model uses a string status. Replace it with a constrained enum/value conversion and explicit attempt scheduling as implementation proceeds.

## 3. Batch contract

Current shared DTOs define:

- Request: `SchemaVersion`, `TerminalId`, collection of events.
- Event: event/site/terminal IDs, terminal sequence, card identifier, event type, occurrence timestamp, device offset.
- Response: `SchemaVersion`, per-event outcome/reason, optional next roster cursor.

Before first release, add:

- Batch/request ID and client software version.
- Contract capabilities/version negotiation.
- Server time and detected clock skew.
- Retry hints for overload/maintenance.
- Explicit validation/error Problem Details outside per-event business outcomes.
- Integrity/auth context defined by terminal authentication ADR.

## 4. Idempotency algorithm

For each authenticated terminal event:

1. Validate route/request terminal ID equals credential terminal ID.
2. Validate terminal is active and assigned to the asserted site.
3. Validate immutable fields, size, supported schema/event type, sequence, and timestamp bounds.
4. Look up `EventId` and `(TerminalId, TerminalSequence)`.
5. If neither exists, insert raw event and return `Accepted`.
6. If an existing row matches all immutable canonical fields, return `Duplicate`.
7. If either key exists with different canonical fields, return `Conflict`; do not overwrite.
8. Commit the batch transaction strategy and return one result per event.

Do not rely on a prior “exists” query without unique database constraints; concurrent requests must still be safe.

## 5. Ordering

- Reader sends lowest eligible terminal sequence first.
- Server accepts delayed events even if higher sequences already arrived, subject to policy/security bounds.
- Sequence gaps are observable but do not necessarily block later ingestion.
- Attendance projection orders principally by occurrence time, with deterministic tie-breakers and clock-skew rules.

## 6. Retry policy

Retry on network failures, timeouts, HTTP 408, 429, and eligible 5xx results. Use exponential backoff with jitter and respect `Retry-After`. Do not repeatedly retry terminal outcomes such as unsupported contract, revoked credential, invalid event, or conflict without intervention.

Persist at least:

- Attempt count.
- Next eligible attempt time.
- Last attempt time.
- Last transport/status category.
- Server reason code safe for operator display.

Limit concurrent sync per terminal to one logical uploader unless the queue design explicitly supports leases.

## 7. Crash consistency

- In-flight is a lease, not a permanently terminal state.
- On startup, expired in-flight leases return to pending.
- Apply server outcomes in one local transaction.
- If the client crashes after server commit but before local outcome commit, it resends and receives `Duplicate`.

## 8. Roster protocol

The reader supplies site/terminal identity and its current cursor. Server returns either:

- Incremental changes after cursor, plus next cursor; or
- A full replacement snapshot when cursor is absent/expired/incompatible.

Reader validates response completeness and writes a staging set before switching active roster version. The cursor advances only after all records commit. Unknown or removed assignments must follow explicit tombstone/expiry rules.

## 9. Connectivity and health

Separate these states:

- Local service reachable.
- Reader connected.
- SQLite writable.
- Terminal credential valid.
- Central server reachable.
- Scan sync healthy/backlogged.
- Roster current/stale/expired.

“Online” alone is not sufficient operational status.

## 10. Capacity and backpressure

- Default batch size currently configured as 100; make this validated configuration.
- Set request/payload limits centrally.
- Monitor pending count, oldest pending age, database size, last success, and failure class.
- Warn before disk exhaustion.
- Never delete pending records automatically to relieve pressure.
- If durable storage cannot accept another event, fail visibly rather than showing success.

## 11. Version rollout

Use additive changes within a supported contract version. Introduce a new version for semantic/breaking changes. Central server should support the previous deployed reader version for an agreed upgrade window. Server advertises minimum/maximum supported versions, and readers fail safely with upgrade-required status.

## 12. Required test scenarios

- Same event and batch sent repeatedly.
- Same event ID with altered card/timestamp.
- Same terminal sequence with another event ID.
- Timeout after central commit.
- Process crash during local outcome update.
- Out-of-order and gapped sequences.
- Large offline backlog and bounded batches.
- Revoked/expired credential.
- Unsupported version.
- Roster cursor expiration/full snapshot.
- Roster transaction failure before cursor commit.
