# ADR-0008: Use versioned at-least-once synchronization with idempotent ingestion

**Status:** Accepted
**Date:** 2026-08-09

## Context

Offline readers will retry after ambiguous timeouts and crashes. Networks cannot guarantee exactly-once delivery, and reader/server versions may be rolled out at different times.

## Decision

Use bounded, explicitly versioned batches delivered at least once. Central ingestion enforces uniqueness by `EventId` and `(TerminalId, TerminalSequence)`, returns per-event accepted/duplicate/rejected/conflict outcomes, and never overwrites conflicting immutable data.

## Consequences

- Crash after central commit is safely recovered by re-delivery.
- Unique constraints and canonical equality logic are required.
- Clients need persistent retry/terminal outcome state.
- Server must support an agreed compatibility window during rollout.

## Alternatives considered

- Exactly-once network protocol: rejected as an unrealistic transport guarantee.
- Delete-on-send client queue: rejected because timeout ambiguity would lose events.
- Unversioned DTOs: rejected because staggered kiosk fleet upgrades are expected.
