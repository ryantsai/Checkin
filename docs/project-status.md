# Project status

**Document state:** Living
**Last reviewed:** 2026-08-10

## Summary

The repository now contains an implemented development vertical slice: a simulated reader can durably queue scans in SQLite, publish a post-commit SignalR message, synchronize scans and manual entries with the central API, and refresh a site-scoped roster. The central model includes people, sites, cards, terminals, credentials, policies, raw events, attendance projections, exceptions, manual entries, roster changes, and audit rows. The kiosk has a touch-oriented PWA surface and a reader-service client. Kiosk Playwright QA now covers the documented smoke flows at 1024x768 and 375x812 with no console errors; authenticated admin browser/axe/screen-reader, real reader hardware, loopback HTTPS, and release deployment remain open. The latest local build passes with zero warnings/errors and all 35 solution tests pass; SQL Server container, hardware, installer, and deployment checks were not run.

## Capability matrix

| Capability | Status | Evidence / remaining work |
| --- | --- | --- |
| .NET 10 solution boundaries | Implemented | Projects and test projects are present in `Attendance.sln`; `dotnet build Attendance.sln` passes with zero warnings/errors. |
| Admin application host | MVP implementation; verification pending | Interactive Server Blazor, Radzen theme/components, Identity, policy registration, typed application services, central endpoints, liveness route, dashboard, attendance review/correction, people/cards, sites/terminals, users/roles, and audit pages exist. Browser/auth-negative/accessibility verification is absent and some workflows remain MVP-limited. |
| Admin authentication and roles | Partial | ASP.NET Core Identity UI/schema, built-in role/policy names, user/role administration services, employee linking, and authorization policies exist. Email is a no-op, first-admin bootstrap, MFA enforcement, and production account operations are not complete. |
| Central attendance schema | Implemented schema; qualification pending | Attendance migrations and `database/sql/attendance.sql` include employees, sites, site assignments, cards, terminals, terminal credentials, policies, raw scans, sessions, session events, exceptions, manual entries, audit, roster changes, and projection work items. Identity has a separate migration history/script. SQL Server container execution is opt-in and was not run in this review. |
| Central scan ingestion and idempotency | MVP implemented; HTTP boundary qualification pending | `POST /api/v1/sync/scan-events` validates schema, terminal/site, card, offset, timestamp, event type, and idempotency by `EventId` and `(TerminalId, TerminalSequence)`, then queues projection work. Focused service tests cover terminal credential site binding/revocation, cross-site/inactive-terminal rejection, and idempotency/conflicts; full HTTP API/auth/concurrency coverage remains. |
| Central attendance derivation | Development implementation; business-rule qualification pending | Accepted scans and manual entries invoke `SqlAttendanceDerivationService`; automatic-toggle and explicit-action policy versions, duplicate observations, unknown/inactive/mismatched cards, missing policy, and projection exceptions are represented. Version activation, append-only correction/reversal/supersession, deterministic scoped rebuild, and a durable hosted worker with lease/retry backoff are implemented. Golden scenarios and approved business rules remain. |
| Kiosk PWA | Partial implementation; smoke QA verified | Installable Blazor WebAssembly PWA, Radzen touch UI, status/feedback states, roster search, manual entry, test-mode simulation, reader HTTP client, SignalR reconnect, service-worker asset caching, privacy masking, ARIA live feedback, and localized rerender exist. Reader pairing headers are sent on HTTP and SignalR when configured, with loopback middleware and token-validation tests. Playwright QA passed at 1024x768 and 375x812 for locale switching/persistence, manual roster search/check-in, simulated card, roster sync, privacy masking, and zero console errors. Offline/reconnect fault journeys, pairing end-to-end/TLS qualification, full WCAG/axe/screen-reader review, real-reader behavior, and production origin/TLS validation remain unverified; browser-side queue persistence is intentionally not used because reader SQLite is authoritative. |
| UI localization | Resource parity implemented; browser qualification pending | Admin resources/culture service and persisted browser selector cover `en-US`, `zh-TW`, and `ja-JP`; the current admin feature pages use the 202-key resource set and a parity test verifies all three `.resx` files. Kiosk resource boundary/selector/persisted browser fallback covers `en`, `zh-TW`, and `ja-JP`. Kiosk Playwright QA verified locale switching/persistence at both target viewports; browser-default fallback, full text-fit coverage, and authenticated admin browser verification remain pending. |
| Physical card reading | Not implemented | `ICardReader` and the PC/SC project boundary exist. `CardReader:Mode=Pcsc` resolves to `UnavailablePcscReader`; `Mode=Test` uses `SimulatedCardReader`; `Mode=None` uses `NoOpCardReader`. No qualified hardware/library adapter exists. |
| Durable local scan queue | Implemented development path | `ScanRecorder` validates identifiers, allocates a durable terminal sequence and event in one SQLite transaction, and publishes only after commit. Queue leasing, retry/backoff, expired-lease recovery, per-event outcomes, and migration preservation tests exist. Disk/busy/crash/soak tests are not complete. |
| Offline manual-entry queue | Implemented development path | Local `/api/v1/reader/manual-attendance` validates employee/action/reason and persists `QueuedManualAttendances`; the worker uploads stable IDs with retryable/non-retryable outcomes. Central authorization and end-to-end tests are pending. |
| Offline roster cache and sync | Implemented development path | Cursor/full-snapshot roster contracts, central `GET /api/v1/sync/roster`, transactional local apply/tombstones, expiry metadata, search, and a periodic/on-demand worker exist. The response is not staged in a separate table and central/browser integration tests are absent. |
| Reader-to-server synchronization | MVP implemented; credential transport provisional | Scan, manual-entry, and roster clients use bounded HTTP requests, leases, retries, and per-event outcomes. Central validation uses individually issued/revocable SHA-256-hashed terminal credentials supplied in `X-Terminal-Credential` (plus `X-Terminal-Id` for roster/manual routes). Header credentials, TLS, enrollment/pairing, rate limits, and negative API tests are not production-ready. |
| Reader local API and status | Implemented development path; production pairing/TLS pending | Loopback `/health/live`, `/api/v1/reader/status`, roster/manual/test-card routes, exact CORS plus Host/Origin middleware, configurable `X-Reader-Pairing-Token` enforcement on reader API/SignalR paths, and `/hubs/card-events` exist. Kiosk HTTP and SignalR clients send the configured pairing header; constant-time exact-match and missing-token security tests exist. Event broadcast is not audience-scoped beyond shared middleware, and the listener is HTTP by default. |
| Attendance corrections | Development workflow implemented; qualification pending | `/attendance` allows authorized audited manual check-in/check-out entries and projection reconciliation. Generic `AttendanceAdjustment` corrections require a reason, support reversal/supersession links, expose append/reverse/effective-list APIs, and trigger deterministic employee/site/date or projection-key rebuilds without modifying raw scans. Approval/resolution UX and golden scenarios remain. |
| Terminal management | MVP services/API | Register terminal, issue/revoke individual credential, site binding, and credential validation services/routes exist. Enrollment bootstrap, secure secret storage, health reporting, and operational UI are incomplete. |
| Installer | Scaffolded and unverified | NSIS script publishes a LocalSystem service and preserves ProgramData SQLite by uninstalling only Program Files. Signing, ACLs, recovery actions, config/enrollment, upgrade/rollback, compilation, and clean-VM validation are absent. |
| Central deployment | Designed, not validated | IIS publish procedure and separate Identity/attendance idempotent scripts exist. Production SQL/IIS/TLS/data-protection, rollback, backup/restore, and staging rehearsal are not verified. |
| Automated tests | Local verification passes; boundary qualification pending | `dotnet build Attendance.sln --no-restore` passes with zero warnings/errors, `dotnet test Attendance.sln --no-build` passes all 35 tests (Domain 5, Application 2, Reader 8, Server integration 20), and `dotnet format Attendance.sln --verify-no-changes --no-restore` passes. Central completion tests cover policy activation, append-only correction reversal, deterministic rebuild, projection retry/lease behavior, terminal credential revocation, and localization key parity. Package vulnerability audit reports no vulnerable packages. SQL Server migration tests run only when `RUN_SQL_SERVER_INTEGRATION_TESTS=true`; browser/admin, hardware, installer, deployment, and fault-injection suites remain open. |

## Current development configuration

- Reader appsettings default to placeholder terminal/site IDs, `CardReader:Mode=Test`, HTTP loopback at `http://127.0.0.1:47621`, and a LocalDB central URL. These values are for development only.
- The kiosk defaults to the reader loopback URL and `Kiosk:TestMode=false`; setting it to true uses an in-memory `TestReaderServiceClient` and does not exercise the worker.
- Central scan ingestion accepts schema version `1`, batches up to `100`, and permits a seven-day device-clock skew in the checked-in configuration.

## Known implementation and release gaps

1. Run the opt-in disposable SQL Server migration test and apply migration scripts to a qualified SQL Server edition.
2. Replace `UnavailablePcscReader` with a qualified adapter after the reader model, PC/SC library, and reconnect behavior are selected.
3. Replace optional static pairing/header credentials with the approved terminal enrollment, protected secret storage, kiosk pairing/session, and loopback HTTPS design.
4. Extend the kiosk Playwright smoke coverage to offline/reconnect/service-worker and fault journeys; add authenticated admin browser/axe/screen-reader, API authentication/authorization, idempotency/concurrency, hardware, installer, and deployment tests.
5. Extend the current admin dashboard, people/cards, attendance, site/terminal, user/role, audit, and correction MVP screens with complete paging, validation, authorization, and error-recovery journeys; resource key parity is implemented but browser/text-fit review remains.
6. Decide card identifier privacy representation, attendance check-in/out policy, duplicate-window overrides, retention, SQL Server support matrix, secret/logging controls, and installer update/rollback strategy.
7. Qualify migration upgrades on fresh and populated databases, including a reader database with unsynchronized events and both central migration histories.

## Open decisions

| ID | Decision | Needed by |
| --- | --- | --- |
| OD-01 | Production SQL Server edition and minimum supported version | Database qualification |
| OD-02 | Supported reader model(s), SDK/license, and PC/SC library | Hardware milestone |
| OD-03 | Explicit check-in/out versus automatic state transition policy | Attendance engine completion |
| OD-04 | Duplicate-tap window and per-site overrides | Scan/attendance acceptance |
| OD-05 | Terminal enrollment and protected credential mechanism | Secure synchronization |
| OD-06 | Loopback HTTPS certificate/trust and browser private-network strategy | Kiosk pilot |
| OD-07 | Production secret store and IIS data-protection key location | Staging deployment |
| OD-08 | Logging sink, retention, redaction, monitoring, and alert routing | Operations |
| OD-09 | Offline roster scope, refresh/expiry, and privacy retention | Kiosk pilot |
| OD-10 | Installer update channel, signing, rollback, and queued-event preservation | Fleet rollout |

## Status update rule

Update this document whenever a listed capability changes state. “Implemented” means code and focused tests exist; “production-ready” additionally requires approved security, deployment, operational, and boundary validation.
