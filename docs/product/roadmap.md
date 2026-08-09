# Product roadmap

**State:** Living
**Planning style:** Outcome-based phases; calendar dates are assigned only after hardware and policy decisions are resolved.

## Status legend

- **Complete:** Exit criteria met and verified.
- **In progress:** Active implementation.
- **Next:** Sequenced next and sufficiently defined.
- **Planned:** Approved direction but not ready to start.
- **Blocked:** Depends on an unresolved decision or external input.

## Phase 0 — Architectural foundation

**Status:** In progress

### Outcomes

- Stable solution/project boundaries.
- Initial domain, contracts, SQL Server and SQLite schemas.
- Admin, kiosk, and reader hosts compile.
- Baseline tests, migrations, installer scaffold, and documentation exist.

### Remaining exit criteria

- CI pipeline runs restore, build, test, format, and dependency audit.
- Template sample features are removed or clearly isolated.
- Coding and release versioning conventions are adopted.
- All initial ADRs are reviewed.

## Phase 1 — Local card capture vertical slice

**Status:** Blocked by OD-02 reader selection

### Outcomes

- Real supported PC/SC reader implementation.
- Stable card normalization and reader reconnect behavior.
- Atomic terminal sequence allocation and SQLite event insert.
- Local SignalR publication after commit.
- Simulated reader for development and CI.

### Exit criteria

- Known test card produces one durable event and kiosk-consumable message.
- Forced reader disconnect/reconnect recovers without service restart.
- Forced service termination loses no committed events.
- Duplicate-observation behavior has approved tests.

## Phase 2 — Offline kiosk experience

**Status:** Planned; depends on Phase 1 and OD-06

### Outcomes

- Kiosk/service pairing and protocol compatibility check.
- Touch-first scan result screen and connectivity diagnostics.
- Local roster lookup and privacy-approved employee display.
- Clear saved-offline, synchronized, unknown, rejected, and conflict states.
- Offline launch, refresh, and reconnect behavior.

### Exit criteria

- Kiosk completes scripted online/offline/reconnect journeys.
- Browser restart does not lose service-owned pending events.
- Local service cannot be accessed from an unapproved web origin.
- Critical views pass accessibility checks.

## Phase 3 — Secure central synchronization

**Status:** Planned; blocked by OD-05 terminal credential design

### Outcomes

- Terminal enrollment/revocation and individual credentials.
- Versioned scan batch endpoint and typed client.
- Idempotent ingestion and per-event outcomes.
- Retry/backoff, queue state transitions, and operator-visible failures.
- Cursor-based roster synchronization.

### Exit criteria

- Repeated identical batch causes no duplicate raw events.
- Conflicting idempotency reuse is quarantined and visible.
- Network fault injection demonstrates eventual synchronization.
- Revoked terminal cannot sync or obtain roster data.
- Roster swap is transactional and leaves event queue intact.

## Phase 4 — Administration and master data

**Status:** Planned

### Outcomes

- Site, employee, card assignment, terminal, and policy management.
- Roles and authorization policies.
- Card assignment history and terminal operational status.
- Audit history for privileged changes.

### Exit criteria

- Each persona can perform only authorized journeys.
- Card reassignment and terminal replacement preserve history.
- Admin UI supports validation, pagination, accessibility, and error recovery.

## Phase 5 — Attendance derivation and corrections

**Status:** Blocked by OD-03/OD-04 and business-rule confirmation

### Outcomes

- Versioned attendance policy model.
- Deterministic projection from scans and adjustments.
- Exception classification for missing/ambiguous/clock-skewed events.
- Authorized correction workflow and recalculation.
- Search, review, and initial export.

### Exit criteria

- Golden scenario suite covers cross-midnight, duplicates, offline delay, clock skew, unknown cards, missing pairs, and corrections.
- Rebuild produces identical projections for identical inputs/policy.
- Original scans remain unchanged through every correction flow.

## Phase 6 — Deployment and operational hardening

**Status:** Planned; several production decisions open

### Outcomes

- Repeatable IIS publish/deploy and both central schema migrations.
- Signed NSIS install, upgrade, rollback, and uninstall flow.
- Production secrets/data-protection, TLS, logging, metrics, and alerts.
- Backup/restore and disaster-recovery procedures.
- Capacity, soak, security, and vulnerability validation.

### Exit criteria

- Staging deployment is reproducible from an approved release artifact.
- Upgrade preserves queued events and roster configuration.
- Restore drill meets recovery objectives.
- Production readiness checklist is approved.

## Phase 7 — Pilot and rollout

**Status:** Planned

### Outcomes

- Controlled pilot at one site with qualified hardware.
- Support training, operational dashboard, and incident feedback loop.
- Measured latency, reliability, queue, and attendance accuracy.
- Phased multi-site rollout and rollback capability.

### Exit criteria

- Pilot targets in the PRD are met or explicitly accepted.
- No unresolved severity-1 security/reliability issue.
- Support and business owners approve fleet rollout.

## Future candidates

These are not committed MVP scope:

- Entra ID federation for administrators.
- Payroll/export integrations.
- Multiple reader vendors and stronger secure-card application modes.
- Scheduling, leave, and overtime modules.
- Multi-instance server scale-out and central realtime backplane.
- Remote reader diagnostics/update orchestration.

## Roadmap maintenance

Move a phase to Complete only when its exit criteria are evidenced by code, tests, deployment artifacts, and documentation. Update `docs/project-status.md` with each capability transition.
