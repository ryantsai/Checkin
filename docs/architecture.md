# Architecture overview

The detailed architecture is maintained in:

- [System architecture](architecture/system-architecture.md)
- [Data architecture](architecture/data-architecture.md)
- [Synchronization architecture](architecture/synchronization.md)
- [Security architecture](architecture/security.md)
- [Architecture decisions](decisions/README.md)

The accepted core is an IIS-hosted modular monolith plus an offline kiosk PWA and a loopback Windows reader service. The reader service—not the browser—owns the durable offline queue. Central raw scans are immutable; attendance is derived and corrections are append-only.

See [project status](project-status.md) before assuming a designed component has been implemented.
