# Requirements traceability

**State:** Living

This matrix maps requirement groups to owning components, design documents, and intended verification. Add case-level links as implementation grows.

| Requirement group | Primary owner | Design source | Verification direction | Current status |
| --- | --- | --- | --- | --- |
| FR-ADM | `Attendance.Server`, Application, SQL infrastructure | `design/admin-web.md`, `architecture/security.md` | Authorization integration tests and browser journeys | Scaffolded |
| FR-RDR | Reader Worker, Abstractions, PC/SC | `design/reader-service.md` | Adapter contract, SQLite transaction, restart, and hardware tests | Interface/schema only |
| FR-KSK | `Attendance.Kiosk` | `design/kiosk-pwa.md` | Playwright offline/reconnect/accessibility scenarios | PWA shell only |
| FR-SYN | Reader Worker, Server, Contracts, Application | `architecture/synchronization.md`, `design/api.md` | Container-backed API/idempotency/fault tests | Contract only |
| FR-ATT | Domain, Application, SQL infrastructure, Server | `design/attendance-engine.md`, `architecture/data-architecture.md` | Golden domain scenarios, projection rebuild, authorization tests | Raw event/adjustment model only |
| NFR-REL | Reader Worker and sync ingestion | `architecture/synchronization.md`, `operations/runbook.md` | Crash, restart, retry, disk pressure, and soak tests | Not verified |
| NFR-PERF | All runtime components | Component designs | Hardware-qualified load/latency tests | Targets only |
| NFR-SEC/PRV | Server, Kiosk, Worker, installer | `architecture/security.md` | Threat-model, auth negative, origin, secret, and data-minimization tests | Development baseline only |
| NFR-AUD | Domain/Application/SQL Server | `architecture/data-architecture.md`, `design/attendance-engine.md` | Immutability and audit completeness tests | Initial schema only |
| NFR-OPS | Server, Worker, installer | `operations/deployment.md`, `operations/runbook.md` | Staging deployment, health, backup/restore, upgrade drill | Scaffolded |
| NFR-ACC | Admin and Kiosk | UI design documents | Automated axe plus keyboard/screen-reader review | Not started |
| NFR-MNT | Whole solution | `AGENTS.md`, development docs | CI build/test/format/vulnerability checks | Local commands defined |

## Traceability rule

When implementing a requirement, add stable test names or test-plan identifiers to this matrix and update its status. Do not mark a requirement verified solely because a happy-path unit test exists.
