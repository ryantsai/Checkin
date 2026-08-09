# ADR-0006: Use ASP.NET Core Identity for admins and unique terminal identities

**Status:** Partially accepted; terminal credential mechanism remains proposed
**Date:** 2026-08-09

## Context

The system needs first-party admin accounts now and independently revocable machine identity for each kiosk. No existing Entra tenant requirement was provided.

## Decision

Use ASP.NET Core Identity as the initial admin authentication system, with policy-based authorization. Require every terminal to receive a unique, revocable credential bound to its server-side terminal/site record. Do not use a fleet-wide shared key.

## Consequences

- Identity UI/schema and account lifecycle are available in-platform.
- Production email/bootstrap/MFA/session policies must be configured.
- Entra federation can be reconsidered without changing core authorization concepts.
- Terminal enrollment, storage, rotation, and credential type require a follow-up ADR.

## Alternatives considered

- Entra ID immediately: deferred because organizational tenant/integration requirements are unknown.
- Shared API key: rejected because compromise cannot be isolated/revoked per terminal.
- Trust request-body terminal ID: rejected because it is caller-controlled.
