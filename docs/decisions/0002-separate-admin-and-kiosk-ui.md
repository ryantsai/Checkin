# ADR-0002: Separate the admin UI from the offline kiosk PWA

**Status:** Accepted
**Date:** 2026-08-09

## Context

Radzen administrative workflows benefit from Blazor Interactive Server rendering, but that model requires an active server connection. Kiosk scanning must keep presenting useful feedback when the central network is unavailable.

## Decision

Use `Attendance.Server` as an Interactive Server Blazor admin application and `Attendance.Kiosk` as a standalone Blazor WebAssembly PWA. Share only stable contracts and design language where appropriate.

## Consequences

- Admin remains server-centric and simpler for secure connected CRUD.
- Kiosk can cache/launch offline and interact with the loopback reader service.
- Two UI applications require coordinated branding, accessibility, testing, and version compatibility.
- The kiosk cannot reuse server-only component/service assumptions.

## Alternatives considered

- One Interactive Server app for both: rejected because offline kiosk behavior would fail with the central circuit.
- Reader service manipulates browser DOM directly: rejected as brittle and insecure.
- Native desktop kiosk: deferred; PWA meets current deployment goals with lower scope.
