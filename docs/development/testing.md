# Testing strategy

## Goals

Testing must demonstrate durability, idempotency, deterministic attendance behavior, authorization, offline UX, and deployability—not only line coverage.

## Test layers

### Domain unit tests

Project: `tests/Attendance.Domain.Tests`

Cover raw-event invariants, policy/time behavior, deterministic derivation, exceptions, adjustments, and correction reversal. These tests should be fast and framework independent.

### Application tests

Project: `tests/Attendance.Application.Tests`

Cover use-case orchestration with explicit ports: ingestion decisions, authorization-independent business behavior, result mapping, roster activation, and projection triggers.

### Reader tests

Project: `tests/Attendance.Reader.Tests`

Use real SQLite where persistence behavior matters. Cover sequence allocation, transactions, publish-after-commit, leases, retry scheduling, migration upgrades, health aggregation, pairing/origin policy, and simulated hardware.

### Server integration tests

Project: `tests/Attendance.Server.IntegrationTests`

Use `WebApplicationFactory<Program>` for HTTP/auth/pipeline tests and Testcontainers SQL Server for constraints/migrations. The existing migration test runs its container only when:

```powershell
$env:RUN_SQL_SERVER_INTEGRATION_TESTS = "true"
dotnet test tests/Attendance.Server.IntegrationTests
```

CI should have a dedicated job where this is always enabled.

### Browser tests

Planned Playwright suite should launch server, kiosk, and simulated reader service. Cover admin authorization/UI and kiosk install/offline/reconnect/update/accessibility flows.

### Hardware qualification tests

Run against every supported reader/card/driver/Windows combination. Include rapid taps, removal timing, disconnect, sleep/resume, service restart, multiple readers, and long soak.

### Installer/deployment tests

Use clean Windows VMs to test NSIS install, upgrade, rollback, repair, uninstall, service recovery, ACLs, ports, certificates, data preservation, and code signatures. Test IIS/schema deployment and backup/restore separately.

## Critical scenario suites

### Durability

- Commit succeeds, process terminates before UI publication.
- Server accepts, reader terminates before local acknowledgment update.
- OS/service restart with large pending queue.
- SQLite busy/full/corrupt simulation.
- Upgrade migration with pending/rejected/conflict rows.

### Synchronization

- Repeated identical batch/event.
- Conflicting event ID and terminal sequence.
- Out-of-order/gapped sequences.
- 429/Retry-After and transient 5xx.
- Revoked/expired terminal credential.
- Unsupported contract versions.
- Long outage/backlog and bounded memory/request size.

### Attendance

Use golden scenarios defined in `design/attendance-engine.md`, including cross-midnight, clock skew, card reassignment, missing pairs, offline delay, and corrections.

### Security

- Role/policy negative matrix.
- Cross-site resource access.
- Malicious loopback origins/unpaired clients.
- Payload and identifier validation.
- Secret/log redaction.
- Terminal credential replay/revocation.

## Quality gates

Default pull-request gate:

```powershell
dotnet restore Attendance.sln
dotnet build Attendance.sln --no-restore
dotnet test Attendance.sln --no-build --no-restore
dotnet format Attendance.sln --verify-no-changes --no-restore
dotnet list Attendance.sln package --vulnerable --include-transitive
```

Feature-specific gates add container, browser, hardware, migration, accessibility, performance, or installer jobs as relevant.

## Test data

- Use synthetic employees/cards only.
- Never copy production card identifiers or attendance records into development/test fixtures.
- Make timestamps/time zones explicit and deterministic.
- Seed enough data to reveal paging/query performance issues.
- Keep golden scenario data human-readable and version controlled.

## Performance validation

Measure local acknowledgment, roster lookup, batch sync, central ingestion, admin queries, queue growth, and projection rebuild. Record hardware/software configuration and use percentiles, not only averages.

## Definition of verified

A capability is verified when its acceptance scenarios pass at appropriate layers and relevant production-like boundaries are exercised. A skipped/gated integration test is not evidence that the container path passed.
