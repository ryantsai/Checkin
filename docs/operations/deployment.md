# Deployment guide

**State:** Target procedure; not yet production validated

## 1. Release artifacts

Produce immutable versioned artifacts:

- Central server publish package.
- Identity and attendance idempotent SQL migration scripts.
- Kiosk PWA assets/version manifest (served from approved web origin).
- Self-contained reader-service publish directory.
- Signed NSIS installer.
- Checksums/software bill of materials and release notes.

Do not build production artifacts interactively on a target server.

## 2. Central IIS deployment

### Prerequisites

- Supported Windows Server and IIS.
- .NET 10 Hosting Bundle.
- HTTPS certificate and DNS binding.
- Selected supported SQL Server and database backup plan.
- Least-privilege IIS application-pool identity and SQL access.
- Persistent data-protection key directory with appropriate ACL.

### Recommended order

1. Back up database and current application/configuration.
2. Put application in maintenance/drain state as required.
3. Apply reviewed Identity SQL migration script.
4. Apply reviewed attendance SQL migration script.
5. Deploy central publish package and environment configuration/secrets.
6. Verify IIS identity ACLs, data-protection keys, HTTPS, host filtering, and connection.
7. Start/warm application.
8. Verify liveness, readiness, login, authorization, and a non-destructive query.
9. Run synchronization compatibility smoke tests with a test terminal.
10. End maintenance and monitor errors/latency.

Central application startup must not automatically migrate production SQL Server.

### Publish example

```powershell
dotnet publish src/Attendance.Server/Attendance.Server.csproj `
  -c Release `
  -o artifacts/server/publish
```

IIS automation, `web.config` hardening, app-pool settings, and rollback scripts remain to be implemented.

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

The current script installs `AttendanceCardReader` as automatic LocalSystem under Program Files. Before production it must add:

- Code-signature verification.
- Restrictive program-data/config/key ACLs.
- Upgrade/repair detection and safe service stop/start.
- Preservation/backup of SQLite and pending events.
- Loopback HTTPS certificate/trust setup.
- Service recovery settings and event/log source.
- Rollback behavior and installer logs.
- Configuration/enrollment workflow.

### Post-install verification

- Service identity/start mode/recovery correct.
- Binary signature valid.
- Listener bound only to loopback.
- SQLite path/ACL/schema healthy.
- Reader discovered.
- Terminal enrolled and site assigned.
- Kiosk paired and protocol compatible.
- Test scan commits locally and synchronizes.

## 4. Kiosk deployment

- Serve PWA over HTTPS from the approved origin.
- Install through managed browser policy/manual approved flow.
- Pin/test managed Edge/Chrome policy for service workers, private-network/loopback access, and certificates.
- Coordinate kiosk and reader protocol versions.
- Define cache update activation and rollback.
- Configure kiosk launch/autostart/fullscreen separately from business application code as appropriate.

## 5. Database release process

- Generate scripts from committed migrations using the local `dotnet-ef` manifest.
- Review for locks, data conversion, defaults, index cost, and rollback/forward-fix.
- Test from empty database and a production-like prior-version backup.
- Apply both contexts in a documented order.
- Record applied artifact/version/checksum.
- Favor expand/migrate/contract changes for reader/server compatibility windows.

## 6. Rollback

Application rollback is allowed only if the previous version is compatible with the applied schema and reader contracts. Prefer forward-fix for destructive schema changes. Reader rollback must preserve SQLite and understand the current schema; never downgrade by deleting the database.

## 7. Production readiness checklist

- All production-blocking open decisions closed.
- Supported version matrix published.
- Secrets/data-protection/terminal credential storage approved.
- Backups and restore drill complete.
- Monitoring/alerts and support ownership active.
- Vulnerability and security testing complete.
- Capacity/soak and offline backlog tests meet targets.
- Installer and IIS deployment rehearsed on clean VMs.
- Rollback/forward-fix paths verified.
