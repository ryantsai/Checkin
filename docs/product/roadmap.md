# Product roadmap

**State:** Living
**Planning style:** Outcome-based phases; calendar dates are assigned only after hardware, security, and policy decisions are resolved.

## Status legend

- **Complete:** Exit criteria met and verified.
- **In progress:** Code exists but boundary, policy, or operational exit criteria remain.
- **Next:** Sequenced next and sufficiently defined.
- **Planned:** Approved direction but not ready to start.
- **Blocked:** Depends on an unresolved decision or external input.

## Phase 0 — Architectural foundation

**Status:** In progress

### Delivered

- Stable .NET 10 project boundaries, domain/application/contracts layers, central and reader EF contexts.
- Initial and follow-up migrations plus generated SQL Server scripts.
- Admin, kiosk, reader hosts and test projects are present.
- Architecture, design, operations, and decision documents are maintained.

### Remaining exit criteria

- Build passes locally with zero warnings/errors, the latest full test run passes all 35 tests, format verification passes, and the package vulnerability audit reports no vulnerable packages from configured sources. SQL Server-container, browser, hardware, installer, and deployment checks remain unrun.
- Template/sample pages and unused assets are removed or clearly isolated.
- Release/versioning conventions and CI pipeline are adopted.
- Initial ADRs and production support/version matrix are approved.

## Phase 1 — Local card capture vertical slice

**Status:** In progress; production hardware blocked by OD-02

### Delivered

- `ICardReader` abstraction with deterministic `SimulatedCardReader` test mode and an explicit unavailable PC/SC seam.
- Identifier normalization, duplicate-observation policy, transactionally allocated terminal sequence, SQLite event queue, post-commit local publisher, leases, retry scheduling, and outcome persistence.
- Loopback status/manual/test-card endpoints and SignalR card-event publisher.

### Exit criteria

- Simulated test card produces one durable event and kiosk-consumable message (unit coverage exists).
- Qualified PC/SC adapter produces the same contract and survives forced disconnect/reconnect.
- Forced service termination loses no committed events; disk/full/busy behavior is tested.
- Duplicate policy and unknown-card handling have approved scenarios.

## Phase 2 — Offline kiosk experience

**Status:** In progress; kiosk smoke QA passed, while pairing/TLS/offline-reconnect/accessibility validation remain

### Delivered

- Touch-first PWA shell with local-versus-central status strip, saved/offline/synchronized/error feedback, privacy-masked names, manual roster entry, and test-mode simulation.
- Reader HTTP status/roster/manual client, SignalR reconnect listener, service-worker asset caching, and explicit blocking states for unavailable reader/storage/service.
- `KioskLocalizer` and the language picker now cover English (`en`), Traditional Chinese (`zh-TW`), Japanese (`ja-JP`), browser-language fallback, and a persisted `localStorage` preference; the home/status surface is localized. Admin `.resx` resources now have 202-key parity across `en-US`, `zh-TW`, and `ja-JP`, with the current feature pages using the resource accessor. Playwright smoke QA passed at 1024x768 and 375x812 for locale switching/persistence, manual roster search/check-in, simulated card, roster sync, privacy masking, ARIA live feedback, dialog focus semantics, and zero console errors. Browser-default fallback, full text-fit/offline-reconnect coverage, authenticated admin browser/axe/screen-reader review, and real-reader/HTTPS checks remain unverified.

### Exit criteria

- The documented kiosk smoke journeys pass in Playwright at 1024x768 and 375x812; full online/offline/reconnect/refresh and service-worker restart journeys still require a browser test suite.
- Reader service remains the authoritative queue; no browser restart loses committed events.
- Pairing/session authorization, exact origins, loopback HTTPS, and managed browser private-network behavior are validated.
- Critical views pass WCAG 2.2 AA keyboard, screen-reader, zoom, contrast, and reduced-motion checks.
- Locale switching and persisted preference survive the tested refresh flow at both target viewports; browser-default fallback, offline launch, untranslated/fallback coverage, and full text-fit remain open.

## Phase 3 — Secure central synchronization

**Status:** In progress; credential transport and boundary tests remain

### Delivered

- Versioned scan, roster, and manual-entry contracts and central routes.
- Terminal/site/card/timestamp validation, per-event outcomes, idempotency by event ID and terminal sequence, projection work queueing, cursor/full-snapshot roster sync, queue leases, retries, and offline manual upload.
- Individual credential issue/revoke/validation services using hashed secrets and site binding.
- Hosted projection processing now leases queued work, applies bounded exponential retry/backoff, honors cancellation, and reconciles expired leases; a scoped rebuild service can deterministically replay raw/manual inputs without changing raw evidence.

### Exit criteria

- Repeated and conflicting batches are covered by API/concurrency tests.
- Network fault injection demonstrates eventual delivery and local outcome durability.
- Revoked terminal cannot sync or obtain roster data; credentials are provisioned through an approved protected enrollment flow rather than a plain header/config value.
- Request limits, rate limiting, telemetry, and backward-compatible schema/version negotiation are validated.

## Phase 4 — Administration and master data

**Status:** In progress

### Delivered

- Central services for employees, sites/policies, card assignments/effective dates, terminals, credential rotation/revocation, user administration, role policies, audit entries, and query snapshots.
- Minimal management API routes for people, sites, terminals, credentials, and card assignment.
- Policy administration supports draft creation and immutable activation/version retirement; correction APIs append mandatory-reason adjustments and reversal/supersession links, with audit rows and `ProblemDetails` failures.

### Exit criteria

- Admin screens provide validated, paged, accessible journeys for people/cards, attendance/exceptions, sites/terminals, users/roles, audit, and corrections.
- Admin and kiosk locale selectors support `en`/`en-US`, `zh-TW`, `ja-JP`, browser fallback, and persisted preferences in the current presentation shells. Admin resource key parity (202 keys) and kiosk switching/persistence are covered by focused/local smoke tests; authenticated admin browser verification and full text-fit/translation review remain pending.
- Server endpoint authorization is tested independently of UI visibility.
- Card reassignment and terminal replacement preserve history and roster change cursors.
- MFA/bootstrap, audit completeness, optimistic concurrency, and error recovery are approved.

## Phase 5 — Attendance derivation and corrections

**Status:** In progress; blocked by OD-03/OD-04 and business-rule confirmation

### Delivered

- Automatic-toggle projection from accepted scans and explicit check-in/check-out derivation from manual entries.
- Sessions, provenance links, policy version, projection work items/reconciliation, and exception records for unknown/inactive/mismatched cards, duplicates, missing policy, and ordering issues.
- Versioned policy management, append-only correction/reversal/supersession, deterministic employee/site/date or projection-key rebuild, and durable hosted reconciliation with retry/backoff are implemented and covered by focused central tests.

### Exit criteria

- Versioned policy management and approved explicit check-in/out semantics.
- Golden scenarios cover cross-midnight, duplicates, delayed offline events, clock skew, unknown cards, missing pairs, and corrections.
- Authorized append-only adjustment/correction workflow can rebuild projections deterministically; raw scans remain unchanged (golden cross-midnight/clock-skew/late-arrival scenarios and business approval remain).
- Search/review/export behavior and retention are approved.

## Phase 6 — Deployment and operational hardening

**Status:** Planned; several production decisions open

### Outcomes

- Repeatable IIS publish/deploy and both central migration scripts.
- Signed NSIS install, upgrade, rollback, and uninstall flow that preserves SQLite events.
- Protected secrets/data-protection, loopback TLS, logging, metrics, alerts, backups, and disaster recovery.
- Capacity, soak, security, vulnerability, and migration-upgrade validation.

### Exit criteria

- Staging deployment is reproducible from approved artifacts on clean VMs.
- Upgrade preserves queued events and roster state; restore drill meets objectives.
- Production support ownership, thresholds, and rollback/forward-fix paths are approved.

## Phase 7 — Pilot and rollout

**Status:** Planned

### Outcomes

- Controlled pilot at one site with qualified hardware and enrolled terminals.
- Support training, operational dashboard, measured latency/reliability/queue/attendance accuracy, and phased rollout/rollback.

### Exit criteria

- PRD pilot targets are met or explicitly accepted.
- No unresolved severity-1 security/reliability issue.
- Support and business owners approve fleet rollout.

## Future candidates

These are not committed MVP scope:

- Entra ID federation for administrators.
- Payroll/export integrations.
- Multiple reader vendors and stronger secure-card application modes.
- Scheduling, leave, and overtime modules.
- Multi-instance central scale-out and realtime backplane.
- Remote reader diagnostics/update orchestration.

## Roadmap maintenance

Move a phase to Complete only when its exit criteria are evidenced by code, tests, deployment artifacts, and documentation. Update `docs/project-status.md` with each capability transition.
