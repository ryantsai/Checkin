# Deployment guide

**State:** Target procedure; not production validated
**Last reviewed:** 2026-08-10

## 1. Release artifacts

An approved release should produce immutable, checksummed artifacts:

- central server publish package;
- `database/sql/identity.sql` and `database/sql/attendance.sql` idempotent scripts for the two EF histories;
- kiosk PWA assets/service-worker manifest from the same protocol-compatible build;
- self-contained `win-x64` reader publish directory;
- signed NSIS installer, SBOM, checksums, and release notes.

The checked-in scripts include the current central migrations (`InitialAttendanceSchema`, `CentralAttendanceMvp`, `ProjectionWorkQueue`) and Identity employee-link migration. They have not been applied to a production SQL Server edition in this review.

## 2. Central IIS deployment

### Prerequisites

- Supported Windows Server/IIS and .NET 10 Hosting Bundle.
- Approved SQL Server version/backup plan and least-privilege application-pool identity.
- DNS/HTTPS certificate, host allowlist, persistent ACL-protected data-protection keys, and protected connection/terminal configuration.
- Staging artifact checksums and migration review.

### Recommended order

1. Back up the database and current app/configuration; record both migration histories.
2. Enter maintenance/drain mode as required.
3. Apply reviewed `identity.sql`, then `attendance.sql` (or an approved expand/contract order).
4. Deploy the central publish package and environment-specific protected configuration.
5. Verify IIS identity ACLs, data-protection keys, HTTPS/host filtering, SQL connection, and log sink.
6. Start/warm the app; verify `/health/live`, login, policy authorization, and non-destructive queries.
7. Run synchronization compatibility smoke tests with a non-production enrolled terminal.
8. End maintenance and monitor errors/latency/backlog.

Central startup must not automatically migrate production SQL Server. The checked-in app currently exposes liveness only; SQL readiness and full telemetry need staging validation.

### Publish example

```powershell
dotnet publish src/Attendance.Server/Attendance.Server.csproj `
  -c Release `
  -o artifacts/server/publish
```

IIS automation, web.config hardening, app-pool settings, migration checksum recording, and rollback scripts remain to be implemented.

## 3. Reader service deployment

### Publish

```powershell
dotnet publish src/Attendance.Reader.Worker/Attendance.Reader.Worker.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -o artifacts/reader-worker/publish
```

### Package

From `installer` with NSIS installed:

```powershell
makensis Attendance.Reader.Worker.nsi
```

The current script installs service key `AttendanceCardReader` as automatic LocalSystem under Program Files, starts it, and removes only that Program Files tree on uninstall. It does not yet configure per-terminal IDs/credentials, protected config, restrictive ACLs, recovery actions, signing, loopback HTTPS, upgrade/repair safety, or rollback. The checked-in appsettings use placeholder IDs and `CardReader:Mode=Test`; they are not deployable production settings.

### Post-install verification (staging only)

- Service identity/start/recovery and binary signature are correct.
- ProgramData SQLite path/ACL/schema are healthy and existing pending rows survive upgrade.
- Listener binds only to loopback and exact kiosk origin/pairing controls work.
- A qualified reader is discovered; if test mode is intentional, exercise a simulated card and confirm queue/publisher only.
- Terminal is enrolled with an individual credential and site assignment.
- Kiosk protocol/origin/certificate pairing is compatible.
- Test scan/manual entry commits locally and synchronizes; repeated delivery yields duplicate, not a second raw event.

## 4. Kiosk deployment

- Serve the PWA from an approved HTTPS origin; development launch uses `https://localhost:7059`/`http://localhost:5133`.
- Install through managed browser policy and validate service-worker cache activation/rollback.
- Configure reader `LocalApi:AllowedOrigins`, loopback HTTPS/certificate trust, pairing/session, and protocol version together.
- Pin/test managed Edge/Chrome private-network/loopback behavior; do not rely on CORS as authentication.
- Configure kiosk fullscreen/autostart outside application code as appropriate.

## 5. Database release process

- Generate/review scripts from committed migrations using the repository `dotnet-ef` tool manifest; do not hand-edit snapshots or scripts without regeneration evidence.
- Test empty database and a production-like prior-version backup, including reader backlog fixtures and migration locks/conversion/index cost.
- Apply both contexts in an explicit documented order and record artifact/version/checksum.
- Prefer expand/migrate/contract changes while older readers remain in the supported upgrade window.

## 6. Rollback

Application rollback is allowed only when the prior binary is compatible with the applied schema and synchronization contracts. Prefer forward-fix for destructive schema changes. Reader rollback must preserve ProgramData SQLite and understand the current migration; never downgrade by deleting or recreating the database.

## 7. Production readiness checklist

- Hardware, SQL Server, attendance policy, duplicate rules, terminal enrollment, loopback TLS, secret store, logging/retention, and installer update decisions closed.
- Build/test/format/vulnerability, API/browser/hardware/accessibility, migration upgrade, backup/restore, capacity/soak, and security tests pass.
- Staging IIS and NSIS deployment rehearsed on clean VMs with signed artifacts.
- Monitoring/alerts/support ownership active; rollback/forward-fix and queued-event preservation verified.
