# ADR-0004: Keep raw scans immutable and append corrections

**Status:** Accepted
**Date:** 2026-08-09

## Context

Attendance records may require correction, but overwriting original card evidence weakens auditability and makes recalculation/debugging unreliable.

## Decision

Persist each raw scan as immutable evidence. Derive attendance sessions from scans plus versioned policy. Corrections append attributed, reasoned adjustments and trigger projection recalculation; they never modify raw scans.

## Consequences

- Complete audit and deterministic rebuild are possible.
- Queries/projections are more sophisticated than direct mutable timesheet rows.
- Retention/storage needs include raw and derived data.
- Application authorization must prevent update/delete workflows for raw events.

## Alternatives considered

- Editable scan/timesheet rows: rejected due to audit and provenance loss.
- Event store for every system entity: not selected; append-only treatment is focused on evidence/audit domains.
