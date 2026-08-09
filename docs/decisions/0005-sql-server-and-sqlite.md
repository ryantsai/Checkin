# ADR-0005: Use SQL Server centrally and SQLite at readers

**Status:** Accepted
**Date:** 2026-08-09

## Context

The organization requires Microsoft SQL Server centrally and a lightweight embedded store on each kiosk. Development should closely match production SQL semantics without requiring a full shared server.

## Decision

Use EF Core SQL Server with SQL Server Express LocalDB for central development, disposable SQL Server containers for integration tests, and a selected SQL Server edition in production. Use EF Core SQLite for the reader queue and roster cache.

## Consequences

- Central queries/migrations use production-like SQL Server behavior.
- Reader has no separate database-service installation.
- Two providers require provider-specific tests and migrations.
- Production SQL edition/version and reader SQLite durability settings remain to be qualified.

## Alternatives considered

- EF InMemory for integration tests: rejected because it does not model relational/SQL Server behavior.
- LocalDB inside the Windows Service: rejected for service/user-context limitations.
- One central database for offline capture: rejected because network outage would block scans.
