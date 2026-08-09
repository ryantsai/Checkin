# Configuration reference

**State:** Living; development defaults documented, production protection pending
**Last reviewed:** 2026-08-10

## Configuration precedence

ASP.NET Core loads appsettings, environment-specific appsettings, environment variables, development User Secrets where configured, and command-line arguments. Never commit production credentials, connection strings, pairing tokens, data-protection keys, or terminal enrollment material. Validate configuration at startup where typed options are registered.

## Central server (`Attendance.Server`)

| Key | Checked-in default | Purpose | Production action |
| --- | --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | SQL Server Express LocalDB `Attendance` | Identity and attendance database | Replace with least-privilege SQL credential/integrated identity in protected configuration. |
| `Attendance:ScanIngestion:SupportedSchemaVersion` | `1` | Accepted sync contract version | Coordinate with deployed reader versions. |
| `Attendance:ScanIngestion:MaxBatchSize` | `100` | Maximum scan events per request | Keep bounded and add request-size/rate-limit policy. |
| `Attendance:ScanIngestion:MaximumClockSkew` | `7.00:00:00` | Accepted device timestamp window | Approve business/security value and monitor skew. |
| `Logging:LogLevel:Default` | `Information` | Application log threshold | Configure sink, retention, redaction, and alerts. |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` | Framework log threshold | Tune with staging evidence. |
| `AllowedHosts` | `*` | Host filtering | Restrict to IIS DNS names; do not use wildcard in production. |

Central startup does not automatically apply production migrations. Apply `database/sql/identity.sql` and `database/sql/attendance.sql` as an explicit release step.

## Reader service (`Attendance.Reader.Worker`)

| Key | Checked-in/default value | Purpose | Validation/production action |
| --- | --- | --- | --- |
| `Urls` | `http://127.0.0.1:47621` | Local API listener | Every URL must be loopback; replace HTTP with approved loopback HTTPS/certificate strategy before browser pilot. |
| `AllowedHosts` | `127.0.0.1;localhost` | ASP.NET host filtering | Keep exact loopback host names. |
| `Storage:DatabaseFile` | `Attendance/reader.db` | Relative SQLite path | Startup rejects rooted paths and `..`; preserve file during installer upgrades. |
| `Storage:DataRoot` | unset | Root for relative database path | Development defaults to LocalAppData; other environments default to CommonAppData. Set an approved ACL-protected path only. |
| `Terminal:TerminalId` | Placeholder GUID in appsettings | Terminal identity | Must be assigned per installation; do not clone. |
| `Terminal:SiteId` | Placeholder GUID in appsettings | Site binding | Must match central terminal enrollment. |
| `Terminal:Credential` | unset | Central credential sent by sync clients | Store in protected Windows configuration/secret mechanism; never commit or log. |
| `LocalApi:AllowedOrigins` | `https://localhost:7059`, `http://localhost:5133` | Exact kiosk CORS origins | Set only the approved kiosk origin(s); CORS is not pairing/authentication. |
| `LocalApi:AllowedHosts` | `127.0.0.1`, `localhost` | Local Host allowlist | Middleware rejects non-loopback hosts and values outside this exact list. Keep loopback-only. |
| `LocalApi:PairingToken` | unset | Optional static `X-Reader-Pairing-Token` filter | Development seam only; replace with short-lived pairing/session credentials and protected storage. |
| `CardReader:Mode` | `Test` | `None`, `Test`, or `Pcsc` adapter selection | `Test` uses simulated channel; `Pcsc` is explicitly unavailable until qualified; use `None` only when intentionally offline. |
| `CardReader:PreferredReaderName` | null | Future adapter selection hint | Validate against qualified reader list; currently not a hardware implementation. |
| `CardReader:DuplicateObservationWindow` | `00:00:02` | Local duplicate suppression window | Approve relationship with central policy/per-site overrides. |
| `CardReader:TestQueueCapacity` | `256` | Bounded simulated-reader channel | Development/test control; keep bounded. |
| `RemoteServer:BaseUrl` | `https://localhost:7045` | Central API origin | Use fixed HTTPS origin with certificate validation; no arbitrary path or HTTP in production. |
| `RemoteServer:SyncBatchSize` | `100` | Scan/manual lease batch maximum | Keep within server max and payload budget. |
| `RemoteServer:SyncInterval` | `00:00:05` | Idle scan/manual retry poll | Tune after capacity testing. |
| `RemoteServer:RosterRefreshInterval` | `00:15:00` | Periodic roster refresh | Align with approved expiry/privacy policy. |
| `RemoteServer:LeaseDuration` | `00:02:00` | Queue lease expiry | Validate against timeout/backlog behavior. |
| `RemoteServer:RequestTimeoutSeconds` | `30` | Central HTTP timeout | Bound and monitor; clients retry only eligible failures. |
| `Logging:LogLevel` | `Information` defaults | Worker logs | Use event/terminal/site/outcome/queue metrics; never card IDs or credentials. |

## Kiosk PWA (`Attendance.Kiosk/wwwroot/appsettings.json`)

| Key | Checked-in default | Purpose |
| --- | --- | --- |
| `Kiosk:ReaderServiceUrl` | `http://127.0.0.1:47621/` | Loopback reader base URI | Must match paired local service and approved browser TLS/origin strategy. |
| `Kiosk:TestMode` | `false` | Use in-memory `TestReaderServiceClient` | Enable only for UI/demo tests; it bypasses the worker and central. |
| `Kiosk:SupportedProtocolVersion` | `1` | Maximum status/event protocol version | Coordinate kiosk/worker release window. |
| `Kiosk:StatusRefreshSeconds` | `10` (clamped 3–120) | Status polling interval | Tune for kiosk fleet and service load. |

## Environment-variable form

ASP.NET Core maps nested keys with double underscores:

```text
RemoteServer__BaseUrl=https://attendance.example.invalid
Terminal__Credential=<protected-value>
LocalApi__AllowedOrigins__0=https://kiosk.example.invalid
```

Examples are placeholders. Environment variables are not the preferred long-term secret store when Windows protected configuration, certificate/key storage, or an approved secret manager is available.

## Configuration change control

- Validate typed options at startup and record the effective non-secret configuration/version in deployment evidence.
- Attendance semantics (policy mode, duplicate windows, expiry) are central versioned data, not silent local overrides.
- Changes to terminal identity/site/credential are enrollment/revocation operations and must be audited.
- Maintain environment-specific checklists without secret values; test kiosk and reader protocol compatibility together.
