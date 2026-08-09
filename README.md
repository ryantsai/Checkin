# Check-in Attendance

Offline-capable USB card-reader attendance system built on .NET 10.

The system combines:

- An IIS-hosted ASP.NET Core Blazor admin application using Radzen and SQL Server.
- An installable Blazor WebAssembly kiosk PWA.
- A localhost .NET Windows Service that accesses the card reader, durably queues events in SQLite, and synchronizes when the network is available.

> The repository is currently an architectural scaffold. It does not yet provide end-to-end physical card capture or synchronization. See [project status](docs/project-status.md) for exact implementation truth.

## Documentation

- [Documentation index](docs/README.md)
- [Product requirements](docs/product/prd.md)
- [Roadmap](docs/product/roadmap.md)
- [System architecture](docs/architecture/system-architecture.md)
- [Component designs](docs/README.md#component-and-interface-design)
- [Development setup](docs/development/getting-started.md)
- [Deployment and operations](docs/README.md#operations)
- [Architecture decisions](docs/decisions/README.md)
- [AI coding-agent instructions](AGENTS.md)

## Solution structure

| Project | Responsibility |
| --- | --- |
| `Attendance.Domain` | Immutable scans, adjustments, and attendance business rules. |
| `Attendance.Application` | Use cases and ports. |
| `Attendance.Contracts` | Versioned shared process-boundary DTOs. |
| `Attendance.Infrastructure.SqlServer` | Central EF Core SQL Server persistence. |
| `Attendance.Server` | Interactive Server Blazor admin, Identity, and central API host. |
| `Attendance.Kiosk` | Offline-capable Blazor WebAssembly PWA. |
| `Attendance.Reader.Abstractions` | Hardware-neutral reader contracts. |
| `Attendance.Reader.Pcsc` | PC/SC implementation boundary. |
| `Attendance.Reader.Worker` | Windows Service, SQLite queue/cache, synchronization, and loopback API. |

## Quick start

Prerequisites are documented in [Getting started](docs/development/getting-started.md).

```powershell
dotnet tool restore
dotnet restore Attendance.sln
dotnet build Attendance.sln
dotnet test Attendance.sln --no-build
```

Run the current hosts in separate terminals:

```powershell
dotnet run --project src/Attendance.Server
dotnet run --project src/Attendance.Reader.Worker
dotnet run --project src/Attendance.Kiosk
```

The central server uses SQL Server Express LocalDB in development. The reader applies SQLite migrations on startup. The runtime card reader is currently a no-op pending hardware implementation.

## Database changes

Central Identity and attendance data use separate EF Core contexts/migration histories in the same SQL Server database. Apply and release both. Generated idempotent deployment scripts are under `database/sql`; do not hand-edit model snapshots.

## Contributing

Read [AGENTS.md](AGENTS.md) and the relevant product/design documents before making changes. Warnings are errors, and changes to behavior, contracts, schemas, configuration, security, or deployment must update documentation and tests in the same change.
