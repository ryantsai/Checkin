# Getting started

## Prerequisites

- Windows development environment.
- .NET SDK 10.0.302 or compatible latest patch allowed by `global.json`.
- SQL Server Express LocalDB.
- PowerShell.
- Docker Desktop only for disposable SQL Server integration tests.
- NSIS only when compiling the reader installer.
- Physical PC/SC reader/driver only after the adapter is implemented.

## Restore and verify

```powershell
dotnet tool restore
dotnet restore Attendance.sln
dotnet build Attendance.sln
dotnet test Attendance.sln --no-build
dotnet format Attendance.sln --verify-no-changes --no-restore
dotnet list Attendance.sln package --vulnerable --include-transitive
```

Warnings are treated as errors.

## Development databases

### Central LocalDB

Default connection in `src/Attendance.Server/appsettings.json`:

```text
Server=(localdb)\mssqllocaldb;Database=Attendance;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True
```

There are two EF Core contexts/migration histories:

- `ApplicationDbContext` for Identity in `Attendance.Server`.
- `AttendanceDbContext` for attendance data in `Attendance.Infrastructure.SqlServer`.

Apply both:

```powershell
dotnet tool run dotnet-ef database update `
  --project src/Attendance.Server `
  --startup-project src/Attendance.Server `
  --context ApplicationDbContext

dotnet tool run dotnet-ef database update `
  --project src/Attendance.Infrastructure.SqlServer `
  --startup-project src/Attendance.Server `
  --context AttendanceDbContext
```

Do not point these commands at production without an approved deployment procedure.

### Reader SQLite

The reader applies its migrations on startup. In Development the database is below the current user's Local Application Data directory at `Attendance/reader.db`. In Production it uses Common Application Data because the service runs non-interactively.

To reset a development reader database, stop the reader process and remove only the confirmed development file. Never delete a production/pilot database or a file containing pending events as a troubleshooting shortcut.

## Run the applications

Open separate terminals:

```powershell
dotnet run --project src/Attendance.Server
dotnet run --project src/Attendance.Reader.Worker
dotnet run --project src/Attendance.Kiosk
```

Generated launch profiles currently use:

| App | HTTPS | HTTP |
| --- | --- | --- |
| Central server | `https://localhost:7045` | `http://localhost:5229` |
| Kiosk | `https://localhost:7059` | `http://localhost:5133` |
| Reader local API | Not configured yet | `http://127.0.0.1:47621` |

The reader CORS allowlist matches the current kiosk launch URLs. If ports change, update launch settings and `LocalApi:AllowedOrigins` together.

Useful current reader checks:

```powershell
Invoke-RestMethod http://127.0.0.1:47621/health/live
Invoke-RestMethod http://127.0.0.1:47621/api/v1/reader/status
```

The runtime reader is intentionally a no-op until a hardware adapter is implemented.

## Development secrets

Use User Secrets rather than committed appsettings:

```powershell
dotnet user-secrets set "Example:Key" "value" --project src/Attendance.Server
dotnet user-secrets set "Example:Key" "value" --project src/Attendance.Reader.Worker
```

Do not use the example key for real implementation; bind validated typed options. Never commit passwords, terminal credentials, connection-string secrets, tokens, or private keys.

## Create migrations

Attendance schema:

```powershell
dotnet tool run dotnet-ef migrations add <MigrationName> `
  --project src/Attendance.Infrastructure.SqlServer `
  --startup-project src/Attendance.Server `
  --context AttendanceDbContext `
  --output-dir Persistence/Migrations
```

Reader schema:

```powershell
dotnet tool run dotnet-ef migrations add <MigrationName> `
  --project src/Attendance.Reader.Worker `
  --startup-project src/Attendance.Reader.Worker `
  --context ReaderDbContext `
  --output-dir Persistence/Migrations
```

After central changes, regenerate idempotent release scripts:

```powershell
dotnet tool run dotnet-ef migrations script --idempotent `
  --project src/Attendance.Server `
  --startup-project src/Attendance.Server `
  --context ApplicationDbContext `
  --output database/sql/identity.sql

dotnet tool run dotnet-ef migrations script --idempotent `
  --project src/Attendance.Infrastructure.SqlServer `
  --startup-project src/Attendance.Server `
  --context AttendanceDbContext `
  --output database/sql/attendance.sql
```

Inspect the migration and SQL diff before committing.

## Troubleshooting

- **LocalDB missing:** install SQL Server Express LocalDB and verify `sqllocaldb info`.
- **HTTPS certificate warning:** use `dotnet dev-certs https --trust` for development only.
- **Kiosk cannot reach reader:** confirm the reader process, port, exact origin allowlist, and browser console. Current HTTP loopback is a development baseline.
- **SQLite migration fails:** preserve/copy the confirmed database before diagnosis; inspect schema/version and logs.
- **Integration test does not start a container:** set the environment variable described in the testing guide and ensure Docker is running.
