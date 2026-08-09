# Reader installer

**State:** NSIS scaffold; not signed, compiled, or validated on a clean Windows VM.

Publish the worker before compiling the NSIS script:

```powershell
dotnet publish ../src/Attendance.Reader.Worker/Attendance.Reader.Worker.csproj -c Release -r win-x64 --self-contained true -o ../artifacts/reader-worker/publish
makensis Attendance.Reader.Worker.nsi
```

The generated service uses LocalSystem. The worker defaults to `CommonApplicationData\Attendance\reader.db` outside development and the script removes only its Program Files install directory, so the SQLite data root is not intentionally removed by uninstall. The shipped worker appsettings still contain placeholder terminal/site IDs, a test reader mode, localhost central URL, and no protected credential; deployment must provision these values before starting the service.

Before distribution, add and validate:

- individual terminal enrollment and protected credential storage (never a shared fleet key or committed appsettings secret);
- qualified PC/SC adapter and reconnect behavior, or an explicitly documented test-mode deployment;
- restrictive ProgramData/config/key ACLs and a least-privilege service-account decision;
- service recovery actions, delayed start/shutdown timeout, upgrade/repair/rollback, and pending-event preservation;
- signed binaries/installer, checksum/SBOM, trusted update channel, and clean-VM install/upgrade/uninstall tests;
- loopback HTTPS/certificate trust, exact browser origins, pairing/session authorization, and firewall/socket binding checks.
