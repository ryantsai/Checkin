# Documentation index

This directory is the source of truth for product intent, technical design, delivery sequencing, and operations. Documents distinguish between **current implementation** and **target design**.

## Start here

1. [Product requirements](product/prd.md) — why the product exists, users, scope, functional requirements, and acceptance criteria.
2. [Project status](project-status.md) — what is implemented now and what is only planned.
3. [System architecture](architecture/system-architecture.md) — system boundaries, components, trust zones, and principal flows.
4. [Roadmap](product/roadmap.md) — delivery phases and exit criteria.
5. [Agent instructions](../AGENTS.md) — repository rules for AI coding agents.

## Architecture

- [System architecture](architecture/system-architecture.md)
- [Data architecture](architecture/data-architecture.md)
- [Synchronization architecture](architecture/synchronization.md)
- [Security architecture](architecture/security.md)

## Component and interface design

- [Admin web design](design/admin-web.md)
- [Kiosk PWA design](design/kiosk-pwa.md)
- [Reader service design](design/reader-service.md)
- [Central API design](design/api.md)
- [Attendance derivation design](design/attendance-engine.md)

## Development

- [Getting started](development/getting-started.md)
- [Engineering conventions](development/engineering-conventions.md)
- [Testing strategy](development/testing.md)

## Operations

- [Configuration reference](operations/configuration.md)
- [Deployment guide](operations/deployment.md)
- [Operational runbook](operations/runbook.md)

## Decisions

Accepted decisions are recorded under [`decisions/`](decisions/README.md). Open decisions are tracked in [project status](project-status.md) and the [roadmap](product/roadmap.md).

## Shared reference

- [Glossary](glossary.md)
- [Requirements traceability](product/traceability.md)

## Document states

- **Accepted**: approved direction; changes require a superseding decision or explicit product change.
- **Draft**: intended direction that still requires validation or an open decision.
- **Living**: continuously updated operational or implementation truth.
- **Proposed**: candidate decision not yet adopted.
