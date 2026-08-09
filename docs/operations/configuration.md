# Configuration reference

**State:** Living; current keys plus required production evolution

## Configuration precedence

ASP.NET Core uses appsettings, environment-specific appsettings, environment variables, User Secrets in development where configured, and command-line arguments. Production secrets must move to an approved secret store/protected source before staging.

## Central server

| Key | Current default | Purpose | Production notes |
| --- | --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | LocalDB `Attendance` | Identity and attendance SQL database | Must use least-privilege production SQL credential/integrated identity outside committed files. |
| `Logging:LogLevel:Default` | `Information` | Application logging threshold | Sink/retention/redaction TBD. |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` | Framework logging threshold | Tune with operational evidence. |
| `AllowedHosts` | `*` | Host filtering | Restrict to deployed hostnames behind IIS. |

Required future typed sections include terminal authentication, sync limits, roster policy, attendance policy defaults, data protection, health, and telemetry.

## Reader service

| Key | Current default | Purpose | Validation/production notes |
| --- | --- | --- | --- |
| `Urls` | `http://127.0.0.1:47621` | Loopback listener | Must remain loopback; HTTPS strategy TBD. |
| `AllowedHosts` | `127.0.0.1;localhost` | Host filtering | Keep restricted. |
| `Storage:DatabaseFile` | `Attendance/reader.db` | Relative SQLite path under selected app-data root | Reject rooted/path-traversal values or model an explicit approved absolute path. Preserve during upgrades. |
| `LocalApi:AllowedOrigins` | Kiosk dev HTTPS/HTTP URLs | Browser CORS allowlist | Exact production kiosk origin only; not a substitute for pairing auth. |
| `CardReader:PreferredReaderName` | `null` | Reader selection | Required/validated when multiple readers possible. |
| `CardReader:DuplicateObservationWindow` | `00:00:02` | Local duplicate observation window | Business rule approval pending. |
| `RemoteServer:BaseUrl` | `https://localhost:7045` | Central server URL | HTTPS, fixed approved origin, validate at startup. |
| `RemoteServer:SyncBatchSize` | `100` | Maximum events per request | Bound to approved min/max; server enforces its own limit. |
| `Logging:LogLevel` | Information defaults | Local logs | Sink, event log/file, retention, redaction TBD. |

Required future protected configuration/state:

- Terminal ID and credential/key reference.
- Pairing bootstrap/session configuration.
- Sync retry/timeouts and max queue thresholds.
- Roster refresh/expiry.
- Reader adapter/vendor parameters.
- Telemetry endpoint and safe installation ID.

## Environment-variable form

ASP.NET Core maps nested keys with double underscores, for example:

```text
RemoteServer__BaseUrl=https://attendance.example.invalid
```

Do not use examples as real values. Environment variables are not the preferred long-term secret store when a stronger protected mechanism exists.

## Configuration change control

- Validate typed options at startup.
- Document defaults and operational impact.
- Configuration that changes attendance semantics must be versioned central policy, not a silent local setting.
- Changes to terminal identity, site, or credential are audited/enrolled operations.
- Maintain an environment-specific configuration checklist without secret values.
