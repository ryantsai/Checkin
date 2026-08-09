# ADR-0003: Reader service owns the durable offline queue

**Status:** Accepted
**Date:** 2026-08-09

## Context

Browser IndexedDB/service-worker state can be cleared, evicted, duplicated across profiles, or unavailable when a browser closes. Attendance scans require stronger durability and direct coordination with USB hardware.

## Decision

The Windows reader service assigns event identity/sequence, commits scans to SQLite, and owns synchronization. The kiosk may cache presentation state but may show recorded success only after service commit.

## Consequences

- Browser restart/update does not lose pending events.
- Local transaction and service recovery become business-critical.
- A loopback authenticated protocol is required.
- Installer upgrades must preserve service data.

## Alternatives considered

- Browser-only IndexedDB queue: rejected for durability/ownership reasons.
- Immediate direct server post from hardware service with no local queue: rejected because outages would lose availability.
- SQL Server LocalDB inside the service: rejected because user-scoped LocalDB is a poor Windows-service store.
