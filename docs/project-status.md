# Project status

**Document state:** Living
**Last reviewed:** 2026-08-09

## Summary

The solution is at an architectural scaffold stage. It builds and its initial tests pass, but it does not yet perform end-to-end card attendance recording or synchronization.

## Capability matrix

| Capability | Status | Evidence / remaining work |
| --- | --- | --- |
| .NET 10 solution boundaries | Implemented | Nine source projects and four test projects in `Attendance.sln`. |
| Admin application host | Scaffolded | Interactive Server Blazor, Radzen registration, Identity, LocalDB connection, liveness endpoint. Business pages are template placeholders. |
| Admin authentication | Scaffolded | ASP.NET Core Identity UI/schema exists. Email sender is a no-op; roles/policies and production account bootstrap are absent. |
| Central attendance schema | Initial | Raw scan and adjustment tables, indexes, migration, and idempotent SQL script exist. Employee, site, terminal, roster, and derived-session tables are absent. |
| Kiosk PWA | Scaffolded | Installable Blazor WebAssembly template and offline asset caching exist. Scan workflow, reader pairing, IndexedDB state, and reconnect UI are absent. |
| Reader Windows Service | Scaffolded | Windows-service host, SQLite migration, loopback status endpoint, liveness endpoint, and SignalR hub exist. |
| Physical card reading | Not implemented | `ICardReader` exists; runtime uses `NoOpCardReader`. No PC/SC package or reader implementation is present. |
| Durable local scan queue | Schema only | SQLite entity and migration exist. No service currently inserts, sequences, retries, or publishes scan events. |
| Offline roster cache | Schema only | Cached assignment entity exists. No roster download, cursor, validation, or expiry behavior exists. |
| Reader-to-server synchronization | Contract only | Request/response DTOs and application port exist. No HTTP endpoint, authentication, client, retry loop, or ingestion implementation exists. |
| Attendance derivation | Not implemented | Architectural intent is documented; no session model or projection worker exists. |
| Corrections | Domain/schema only | Append-only adjustment model/table exists; no workflows or authorization exists. |
| Terminal authentication | Not implemented | Individual revocable credentials are an accepted requirement, but enrollment and validation are open. |
| Installer | Scaffolded | NSIS script installs the worker as LocalSystem. Upgrade, signing, configuration, recovery, and compilation are unverified. |
| Central deployment | Designed | IIS single-instance target accepted. Publish/IIS automation and operational validation are absent. |
| Automated tests | Initial | Domain, contract, reader model, and opt-in SQL Server migration tests exist. No API, browser, offline, auth, or hardware tests yet. |

## Known implementation gaps

1. `Attendance.Server` maps no terminal synchronization API.
2. `Attendance.Reader.Worker` exposes loopback endpoints without pairing-token authorization; safe only for development.
3. The loopback listener currently uses HTTP. Production browser compatibility and certificate provisioning are unresolved.
4. Card identifiers are stored as plain normalized strings. Masking, hashing, and operational lookup requirements need a final decision.
5. The central application has two EF Core contexts sharing one database: Identity and attendance. Release tooling must apply both migration sets.
6. Central readiness checks do not yet test SQL Server; the reader readiness surface does not yet test reader or queue state.
7. The reader service creates its SQLite directory at host composition time and applies migrations on startup. Upgrade/recovery tests are required before production.
8. Template sample pages and Bootstrap assets remain in both UI applications.

## Open decisions

| ID | Decision | Needed by |
| --- | --- | --- |
| OD-01 | Production SQL Server edition and minimum supported version | Before production database qualification |
| OD-02 | Exact supported reader model(s), SDK/license, and PC/SC library | Before hardware milestone |
| OD-03 | Explicit check-in/out versus automatic state transition policy | Before attendance engine implementation |
| OD-04 | Duplicate-tap window and per-site overrides | Before scan ingestion completion |
| OD-05 | Terminal enrollment and credential mechanism | Before online synchronization |
| OD-06 | Loopback HTTPS certificate and browser trust strategy | Before kiosk pilot |
| OD-07 | Production secret store and IIS data-protection key location | Before staging deployment |
| OD-08 | Logging sink, retention, redaction, monitoring, and alert routing | Before staging operations |
| OD-09 | Offline roster scope, refresh interval, expiry, and privacy retention | Before kiosk pilot |
| OD-10 | Installer update channel, code signing, rollback, and queued-event preservation | Before fleet rollout |

## Status update rule

Update this document whenever a listed capability changes state. A capability becomes “Implemented” only when code, tests, and relevant operational/documentation work are complete.
