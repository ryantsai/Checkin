# Reader installer

Publish the worker before compiling the NSIS script:

```powershell
dotnet publish ../src/Attendance.Reader.Worker/Attendance.Reader.Worker.csproj -c Release -r win-x64 --self-contained true -o ../artifacts/reader-worker/publish
makensis Attendance.Reader.Worker.nsi
```

The generated service uses LocalSystem as requested. The SQLite database is deliberately stored under the common application-data directory and is not removed by the uninstaller in the final installer design. The current scaffold must be reviewed before distribution, particularly service upgrade behavior, code signing, loopback TLS, firewall policy, and preservation of queued events.
