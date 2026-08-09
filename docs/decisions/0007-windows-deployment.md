# ADR-0007: Deploy centrally to IIS and locally as an NSIS-installed Windows Service

**Status:** Accepted
**Date:** 2026-08-09

## Context

The target environment is Windows, the central host is on-premises, and USB hardware access requires a persistent local process that starts after reboot.

## Decision

Host one central ASP.NET Core instance under IIS. Publish the reader as a .NET Windows Service and install it with NSIS. The initial service account is LocalSystem, subject to least-privilege review.

## Consequences

- Fits existing Windows administration and automatic startup.
- Requires .NET Hosting Bundle/IIS configuration centrally and signed NSIS lifecycle locally.
- LocalSystem increases security impact and may be replaced/specially accepted before production.
- Installer must preserve SQLite/config/credentials through upgrade/uninstall policy.

## Alternatives considered

- Central containers/Linux: not selected for the stated IIS requirement.
- User startup application: rejected because login/session lifecycle is unreliable for durable capture.
- Plain console process without service registration: rejected for production operations.
