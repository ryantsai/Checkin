# Attendance derivation design

**State:** Deterministic projection, policy activation, correction workflow, and durable reconciliation implemented; business-rule qualification remains

## 1. Purpose

The attendance engine converts immutable raw scans plus append-only adjustments into human-readable attendance sessions and exceptions. It is a deterministic central projection, not part of the reader service.

The MVP uses an automatic toggle policy for card presentations (open a session when none exists, complete the open session on the next eligible observation), plus explicit check-in/check-out manual entries. Versioned policy candidates can be created as drafts and activated once; activated versions are immutable and activation retires the prior site version. Unknown cards, inactive employees, site mismatches, duplicate-window observations, missing check-ins, and out-of-order actions are recorded as exceptions. Projection work is queued separately from immutable scans and is processed by a hosted lease/retry worker as well as the reconciliation endpoint.

## 2. Inputs

- Raw scan event and central receipt time.
- Card assignment history effective at relevant time.
- Employee/site assignment.
- Site time zone.
- Versioned attendance policy.
- Prior raw events in the calculation window.
- Authorized adjustments.
- Algorithm version.

## 3. Outputs

- Attendance session or daily attendance status.
- Ordered contributing event IDs.
- Policy and algorithm version.
- Start/end instants and displayed site-local values.
- Exception codes and resolution state.
- Projection creation/supersession metadata.

## 4. Determinism

For the same ordered inputs, assignment history, policy version, and algorithm version, output must be identical. Use `TimeProvider` only for metadata timestamps; business results must not depend on uncontrolled “now.”

Tie-break equal occurrence timestamps using stable terminal/event ordering. Device clock trust/fallback must be explicit policy, not an incidental query sort.

## 5. Processing model

Central ingestion may derive immediately after commit, while `AttendanceProjectionBackgroundService` durably polls queued/failed work. Each item is leased with an expiry, attempts are recorded, transient failures receive capped exponential backoff, and cancellation releases the lease. The worker is a bounded hosted processor rather than a fire-and-forget task.

Projection transaction boundaries should prevent partially updated employee/day results. Store enough provenance to rebuild and compare.

## 6. Candidate exception taxonomy

- Unknown card at event time.
- Inactive employee/card/terminal.
- Duplicate observation/event.
- Missing check-in or check-out.
- Consecutive same-direction actions.
- Cross-site overlap.
- Device clock skew/out-of-bounds timestamp.
- Event arrived after period close.
- Policy ambiguity or projection version mismatch.
- Synchronization conflict.

Exact effects depend on open business rules.

## 7. Corrections

Corrections never update raw scans. An adjustment includes:

- Adjustment ID and typed target.
- Adjustment type and structured payload.
- Mandatory reason.
- Actor and authorization scope.
- UTC creation time.
- Optional approval/reversal relationship.

Changing a correction creates a reversal/superseding adjustment rather than editing history. Projection is rebuilt from the complete active adjustment chain.

## 8. Policy versioning

Policies should be immutable after activation and identified by stable version. Decide whether policy updates apply only prospectively or trigger explicit approved recalculation. Store the evaluated policy version with every projection.

Policy candidates include:

- Explicit versus automatic action selection.
- Duplicate window.
- Workday boundary and overnight behavior.
- Grace periods and rounding.
- Maximum shift/session duration.
- Clock-skew thresholds.
- Missing-pair treatment.
- Late-arriving event close/reopen rules.

Payroll rules are out of scope for MVP.

## 9. Rebuild and reconciliation

`IAttendanceProjectionRebuilder` provides a controlled rebuild by employee/site/date range or projection key that:

1. Reads a stable input set.
2. Calculates new projection version.
3. Compares with current projection.
4. Writes/supersedes transactionally.
5. Emits audit/metrics for changed outcomes while leaving raw scans, manual entries, and audit evidence append-only.

Regular reconciliation detects raw events without projections, projection provenance gaps, and inconsistent policy versions. Rebuild ordering is deterministic by occurrence time, terminal ID/sequence, and event ID; `TimeProvider` is used only for metadata.

## 10. Golden test suite

Use table-driven scenarios covering:

- Normal single shift.
- Multiple shifts per day.
- Cross-midnight shift and time-zone/DST boundary where applicable.
- Rapid duplicate taps.
- Offline events arriving days later/out of order.
- Unknown card later assigned.
- Device clock ahead/behind threshold.
- Missing first/last event.
- Card reassignment effective boundary.
- Terminal/site mismatch.
- Correction, reversal, and rebuild.

Golden scenarios must document expected raw evidence, projection, exceptions, and audit—not only a final duration.
