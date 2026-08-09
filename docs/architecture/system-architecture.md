# System architecture

**State:** Accepted direction, partially implemented
**Last reviewed:** 2026-08-09

## 1. Architectural drivers

- Continue recording during central-network outages.
- Give immediate local feedback without trusting browser persistence for business-critical data.
- Support USB card readers through replaceable adapters.
- Preserve raw evidence and support auditable correction.
- Deploy on Windows with IIS, SQL Server, and a locally installed service.
- Start with one central instance and avoid unnecessary distributed-system infrastructure.

## 2. System context

```mermaid
flowchart LR
    employee["Employee / card holder"]
    operator["Kiosk operator"]
    admin["Administrator / attendance manager / auditor"]
    card["Contactless employee card"]
    reader["USB card reader"]
    kiosk["Kiosk PWA"]
    service["Reader Windows Service"]
    central["Central Attendance Server"]
    sql["SQL Server"]

    employee --> card --> reader --> service
    operator --> kiosk
    kiosk <-->|"Loopback HTTP/SignalR"| service
    service <-->|"HTTPS sync and roster"| central
    admin -->|"HTTPS"| central
    central --> sql
```

## 3. Deployment view

### Central Windows server

- IIS terminates and hosts the ASP.NET Core Blazor application.
- One `Attendance.Server` instance serves the admin UI and central APIs.
- SQL Server is the durable central store.
- Identity and attendance use separate EF Core contexts in the same database and separate migration histories.

### Each kiosk PC

- Managed Edge/Chrome runs the installed `Attendance.Kiosk` PWA.
- `Attendance.Reader.Worker.exe` runs as a Windows Service.
- Reader service binds only to loopback (`127.0.0.1`/`localhost`).
- SQLite below application-data storage holds pending events and site roster cache.
- USB reader connects through PC/SC/vendor driver.

## 4. Container responsibilities

| Container | Owns | Must not own |
| --- | --- | --- |
| Admin Blazor server | Admin presentation, Identity UI, composition, central HTTP/SignalR boundaries | Attendance rules inside components; direct hardware access |
| Central API | Terminal auth, validation, idempotent ingestion, roster delivery, admin integration surface | Hardware callbacks; browser-local state |
| Application layer | Use-case orchestration and ports | EF implementation details or UI rendering |
| Domain layer | Immutable scan/adjustment invariants and attendance policy logic | HTTP, EF Core, Identity, PC/SC |
| SQL infrastructure | EF mappings, repositories/ports, migrations | Public transport DTO ownership |
| Kiosk PWA | Offline UI shell, pairing client, local state projection, feedback | Authoritative pending queue or secrets |
| Reader Worker | Hardware observation, sequence allocation, SQLite commit, local event publication, sync/retry, roster cache | Central attendance derivation or admin identity |
| Reader PC/SC adapter | Reader discovery and card observation normalization | Queue, HTTP sync, employee lookup |

## 5. Source dependency model

```mermaid
flowchart TD
    server["Attendance.Server"] --> app["Attendance.Application"]
    server --> contracts["Attendance.Contracts"]
    server --> sqlinfra["Attendance.Infrastructure.SqlServer"]
    sqlinfra --> app
    sqlinfra --> domain["Attendance.Domain"]
    app --> domain
    app --> contracts

    kiosk["Attendance.Kiosk"] --> contracts

    worker["Attendance.Reader.Worker"] --> contracts
    worker --> abstractions["Attendance.Reader.Abstractions"]
    worker --> pcsc["Attendance.Reader.Pcsc"]
    pcsc --> abstractions
```

Hosts are composition roots. Domain and contracts remain independently testable. New project references must preserve this direction.

## 6. Principal flows

### Local scan

1. PC/SC adapter emits `CardObservation`.
2. Reader use case normalizes/validates the identifier and applies duplicate observation policy.
3. One SQLite transaction allocates the next terminal sequence and inserts the pending event.
4. Transaction commits.
5. Reader publishes a local `CardPresentedMessage` to paired kiosk clients.
6. Kiosk resolves privacy-approved display data from the local result/roster and shows locally recorded status.

Steps 2–5 are target design; only the abstraction, schema, and hub shell currently exist.

### Central synchronization

1. Sync worker selects a bounded ordered batch of eligible pending events.
2. It authenticates the terminal and sends the versioned request over HTTPS.
3. Central endpoint validates terminal/site/contract and ingests each event idempotently.
4. Server returns an outcome per event.
5. Reader updates local outcomes transactionally and retries only retryable failures.
6. Central projection updates attendance and notifies appropriate server-side UI consumers if needed.

### Roster refresh

1. Reader submits current roster cursor/version.
2. Server returns a site-scoped snapshot or incremental changes.
3. Reader validates the complete response.
4. Reader applies changes in one SQLite transaction and advances cursor last.

## 7. Consistency model

- Local scan durability is immediate on SQLite commit.
- Central scan visibility is eventually consistent during outages.
- Delivery is at least once; ingestion is idempotent.
- Attendance projections are eventually consistent with raw scans and adjustments.
- Roster cache is a versioned replica and never the central source of truth.
- Admin edits require central connectivity.

## 8. Availability and failure containment

| Failure | Expected behavior |
| --- | --- |
| Central server/network unavailable | Reader continues durable capture; kiosk shows offline status. |
| Browser closes/reloads | Reader queue remains intact; kiosk reconnects and requests current status. |
| Reader service restarts | SQLite migration/recovery runs; pending events resume; kiosk shows unavailable until ready. |
| USB reader disconnects | Service remains alive, reports degraded readiness, retries discovery. |
| SQLite unavailable/full | Do not report saved success; surface blocking error; never drop old pending events to make room silently. |
| Duplicate batch delivery | Server returns duplicate/accepted outcome without another row. |
| Contract mismatch | Stop unsafe sync, keep queue, expose actionable upgrade state. |
| Terminal credential revoked | Keep queue, reject further roster/sync, require administrative recovery. |

## 9. Scaling posture

MVP uses one central application instance and one SQL Server database. No SignalR backplane or distributed cache is required. Before adding another server instance, decide session/circuit routing, shared data-protection keys, realtime scale-out, migration coordination, and readiness semantics.

Reader fleets scale horizontally because each terminal has isolated hardware, SQLite, sequence, and credential state.

## 10. Technology baseline

| Area | Baseline |
| --- | --- |
| Runtime | .NET / ASP.NET Core 10 |
| Admin UI | Blazor Web App, Interactive Server, Radzen |
| Kiosk | Standalone Blazor WebAssembly PWA |
| Central persistence | EF Core 10 + SQL Server; LocalDB in development |
| Reader persistence | EF Core 10 + SQLite |
| Local realtime | ASP.NET Core SignalR over loopback |
| Service hosting | .NET web host as Windows Service |
| Central hosting | IIS, single instance |
| Installer | NSIS |
| Tests | xUnit, WebApplicationFactory, Testcontainers SQL Server; Playwright planned |

## 11. Architectural fitness checks

- Solution dependency graph has no cycles.
- Domain/Contracts projects remain free of UI, EF, and reader packages.
- Raw-event tables expose no application update/delete workflow.
- Queue tests cover commit-before-publish and restart recovery.
- API integration tests cover repeated and conflicting idempotency keys.
- Browser tests exercise offline launch and local service reconnect.
- Central application startup does not auto-migrate production SQL Server.
