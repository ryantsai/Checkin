# Architecture decision records

ADRs capture decisions that are costly to reverse. Accepted ADRs are historical records: change direction by adding a new ADR that supersedes the old one rather than rewriting the original conclusion.

| ADR | Decision | Status |
| --- | --- | --- |
| [0001](0001-modular-monolith-central-server.md) | Central server is a modular monolith | Accepted |
| [0002](0002-separate-admin-and-kiosk-ui.md) | Separate Interactive Server admin and offline PWA kiosk | Accepted |
| [0003](0003-reader-service-owns-offline-queue.md) | Reader service owns the durable offline queue | Accepted |
| [0004](0004-immutable-scan-events.md) | Raw scans are immutable; corrections append adjustments | Accepted |
| [0005](0005-sql-server-and-sqlite.md) | SQL Server centrally and SQLite at readers | Accepted |
| [0006](0006-authentication-baseline.md) | ASP.NET Core Identity for admins and unique terminal credentials | Partially accepted; terminal mechanism open |
| [0007](0007-windows-deployment.md) | IIS central host and Windows Service installed by NSIS | Accepted |
| [0008](0008-versioned-idempotent-sync.md) | Versioned at-least-once synchronization with idempotent ingestion | Accepted |

## ADR template

```markdown
# ADR-NNNN: Title

**Status:** Proposed | Accepted | Superseded by ADR-NNNN
**Date:** YYYY-MM-DD

## Context

## Decision

## Consequences

## Alternatives considered
```
