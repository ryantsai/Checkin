# ADR-0001: Use a modular monolith for the central server

**Status:** Accepted
**Date:** 2026-08-09

## Context

The initial system needs an admin UI, terminal APIs, Identity, attendance rules, SQL persistence, and realtime status, but targets one IIS application instance. Independent service deployment would add authentication, networking, release, observability, and consistency cost before scale requires it.

## Decision

Build one `Attendance.Server` ASP.NET Core deployment containing the admin Blazor UI and central APIs. Preserve internal project/feature boundaries so domain, application, contracts, and infrastructure remain separable.

## Consequences

- Simpler deployment, transactions, diagnostics, and local development.
- UI and API share one release cadence initially.
- Boundaries require discipline because process separation does not enforce them.
- If scale/ownership later requires service extraction, versioned contracts and application ports provide seams.

## Alternatives considered

- Separate admin web and API services: rejected initially as unnecessary operational complexity.
- Single undifferentiated web project: rejected because it would entangle UI, business rules, and persistence.
