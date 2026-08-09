# AGENTS.md

## Mission

Build a reliable, offline-capable attendance system in which a Windows card-reader service durably records scans, a kiosk PWA gives immediate feedback, and a central ASP.NET Core application administers data and derives attendance records.

This file contains repository-wide instructions for coding agents. Read `docs/README.md`, `docs/project-status.md`, and the relevant architecture/design document before changing behavior.

## Current state

The repository is an architectural scaffold, not a finished product. It currently contains:

- .NET 10 solution and project boundaries.
- Interactive Server Blazor admin shell with Radzen and ASP.NET Core Identity.
- Blazor WebAssembly PWA shell.
- Windows-service-compatible reader host with loopback health/status endpoints and SignalR hub.
- SQL Server and SQLite EF Core contexts, migrations, and initial schema scripts.
- Immutable raw scan and adjustment models plus synchronization DTOs.
- Test project structure and an NSIS installer scaffold.

It does **not** yet contain a working PC/SC adapter, scan persistence workflow, synchronization endpoint/client, terminal enrollment, roster synchronization, attendance-session derivation, production UI, or production security hardening. Never document or report these as implemented until the code and tests exist.

## Repository map

| Path | Responsibility |
| --- | --- |
| `src/Attendance.Domain` | Framework-independent business model and invariants. |
| `src/Attendance.Application` | Use cases and application ports. |
| `src/Attendance.Contracts` | Versioned process-boundary DTOs. |
| `src/Attendance.Infrastructure.SqlServer` | Central SQL Server persistence. |
| `src/Attendance.Server` | IIS-hosted Blazor admin UI, Identity, and central APIs. |
| `src/Attendance.Kiosk` | Offline-capable Blazor WebAssembly PWA. |
| `src/Attendance.Reader.Abstractions` | Hardware-neutral card-reader interfaces. |
| `src/Attendance.Reader.Pcsc` | PC/SC implementation boundary. |
| `src/Attendance.Reader.Worker` | Windows Service, SQLite queue/cache, sync client, and loopback API. |
| `tests` | Unit, integration, and reader tests. |
| `database/sql` | Generated, reviewable SQL Server deployment scripts. |
| `installer` | Reader-service NSIS packaging. |
| `docs` | Product, architecture, design, development, and operations source of truth. |

## Non-negotiable architecture rules

1. Raw card scans are immutable and append-only.
2. Corrections append audited adjustments; they never rewrite raw scans.
3. The reader service owns durable offline scan storage. Browser storage is never the authoritative queue.
4. A kiosk may show “recorded” only after the reader service commits the event to SQLite.
5. Synchronization is at-least-once and server-side processing is idempotent by `EventId` and `(TerminalId, TerminalSequence)`.
6. Persist instants in UTC and retain the device-reported UTC offset for audit.
7. Treat a card UID as an identifier, not an authentication secret.
8. Hardware code stays behind `ICardReader`; application and domain projects must not depend on PC/SC libraries.
9. UI components do not query EF Core contexts directly or contain attendance rules.
10. Persistence entities are not public API contracts.
11. The loopback service binds only to loopback interfaces. Do not expose it to the LAN.
12. Do not automatically migrate the central production database when the IIS process starts.

## Dependency direction

- `Domain` depends on no other solution project.
- `Contracts` contains serialization contracts and does not depend on persistence or UI.
- `Application` may depend on `Domain` and `Contracts`.
- Infrastructure implements application ports and may depend on `Application` and `Domain`.
- Hosts compose dependencies; lower layers must never reference hosts.
- `Reader.Pcsc` depends only on `Reader.Abstractions` plus the selected PC/SC library.

Do not introduce circular project references. Prefer vertical feature folders inside hosts and application projects over broad `Services` or `Helpers` buckets.

## Coding conventions

- Target `net10.0`; do not introduce preview framework APIs.
- Nullable reference types and implicit usings remain enabled.
- Warnings are errors. Do not suppress warnings without a documented reason.
- Prefer sealed types unless inheritance is intentional.
- Prefer constructor injection and explicit service lifetimes.
- Use `IDbContextFactory<TContext>` for Blazor circuits and background workers when scope lifetime is not request-bound.
- Use `TimeProvider` for new time-dependent business logic so it can be tested.
- Propagate `CancellationToken` through asynchronous I/O.
- Use structured `ILogger` messages; never log card identifiers, credentials, tokens, or full employee records at Information level.
- Use options classes with validation for configuration. Avoid scattered string configuration keys.
- Keep HTTP and SignalR handlers thin; delegate to application use cases.
- Return versioned DTOs and Problem Details from HTTP APIs.
- Maintain backward compatibility for already released synchronization contract versions.

## Data and migrations

- Central development database: SQL Server Express LocalDB.
- Central production database: SQL Server; exact edition/minimum version remains an open decision.
- Reader local database: SQLite under application-data storage.
- Integration tests: disposable SQL Server container.

Add an EF Core migration for every schema change. Inspect generated migrations and regenerate the SQL scripts under `database/sql` when central schemas change. Never hand-edit generated model snapshots. Reader database upgrades must preserve unsynchronized events.

## Security rules

- Enforce authorization at server endpoints as well as in UI visibility.
- Admin authentication currently uses ASP.NET Core Identity.
- Every terminal must eventually receive an individual revocable credential; never add a shared fleet-wide API key.
- Keep secrets out of committed `appsettings*.json`. User Secrets are acceptable only for development.
- Loopback browser access requires an explicit origin allowlist and, before production, pairing/token enforcement plus an approved HTTPS strategy.
- Validate terminal identity, request size, schema version, timestamps, sequence numbers, and card identifier format at synchronization boundaries.
- Any change affecting authentication, authorization, card identifiers, roster data, or audit records requires focused security tests and documentation updates.

## UI rules

- Admin UI: Blazor Web App, global Interactive Server rendering, Radzen components.
- Kiosk UI: Blazor WebAssembly PWA designed for touch, intermittent connectivity, and clear local-versus-central status.
- Accessibility target is WCAG 2.2 AA for production screens.
- Never rely on color alone for success, warning, or failure states.
- Kiosk flows must remain understandable at typical kiosk distance and recover cleanly after refresh/restart.

## Verification

Run from the repository root:

```powershell
dotnet restore
dotnet build Attendance.sln
dotnet test Attendance.sln --no-build
dotnet format Attendance.sln --verify-no-changes --no-restore
dotnet list Attendance.sln package --vulnerable --include-transitive
```

Run disposable SQL Server integration tests when Docker is available:

```powershell
$env:RUN_SQL_SERVER_INTEGRATION_TESTS = "true"
dotnet test tests/Attendance.Server.IntegrationTests
```

For UI changes, add or update browser tests once that suite exists and verify offline/reconnect states. For migration changes, apply migrations to a fresh database and an upgrade fixture containing pending reader events.

## Documentation requirements

Update documentation in the same change when behavior, contracts, architecture, configuration, deployment, security posture, or delivery scope changes.

- Product scope and acceptance criteria: `docs/product/prd.md`
- Delivery sequence: `docs/product/roadmap.md`
- Current implementation truth: `docs/project-status.md`
- Architecture and constraints: `docs/architecture/`
- Component behavior and APIs: `docs/design/`
- Developer workflows: `docs/development/`
- Deployment and support: `docs/operations/`
- Durable decisions: `docs/decisions/`

Create a new ADR for a significant decision that is costly to reverse. Do not silently overwrite accepted ADR history; supersede it with a new ADR.

## Completion checklist

Before declaring work complete:

1. Confirm implementation matches the PRD and relevant design document.
2. Add tests at the lowest useful layer and integration tests for boundary behavior.
3. Run the applicable verification commands.
4. Check migrations, configuration, and installer impact.
5. Update `docs/project-status.md` and roadmap status if capability changed.
6. Report explicitly what was verified and what remains unverified.

Do not initialize, commit, push, deploy, install services, create databases, or alter external infrastructure unless the user explicitly requests it.
