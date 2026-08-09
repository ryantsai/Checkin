# Security architecture

**State:** Draft threat model and accepted baseline; production controls incomplete

## 1. Assets

- Employee identity and attendance history.
- Card assignments and identifiers.
- Raw scan evidence and correction audit.
- Admin credentials, sessions, recovery codes, and data-protection keys.
- Terminal credentials and enrollment state.
- Pending offline events and cached roster.
- Installer/update artifacts and service configuration.

## 2. Trust zones

```mermaid
flowchart LR
    subgraph kioskpc["Kiosk PC — partially trusted endpoint"]
      browser["Kiosk PWA — untrusted browser context"]
      loopback["Loopback boundary"]
      worker["Reader Windows Service"]
      sqlite["SQLite queue / roster"]
      usb["USB reader / card input"]
      browser <--> loopback <--> worker
      worker --> sqlite
      usb --> worker
    end

    subgraph serverzone["Central server trust zone"]
      iis["IIS / Attendance.Server"]
      sql["SQL Server"]
      iis --> sql
    end

    worker -->|"Mutually authenticated terminal HTTPS design TBD"| iis
    adminbrowser["Admin browser"] -->|"HTTPS + Identity"| iis
```

The browser, card input, local network, and terminal clock are not trusted. LocalSystem currently runs the worker but should not imply the workstation itself is trusted.

## 3. Primary threats and controls

| Threat | Required controls |
| --- | --- |
| Malicious website calls loopback API | Loopback binding, strict origin allowlist, pairing token/session, HTTPS/private-network browser testing, no state-changing anonymous endpoints. |
| LAN access to reader service | Bind explicitly to loopback; installer/firewall validation; automated socket test. |
| Forged terminal events | Individual terminal credential, server-side terminal/site binding, request validation, revocation, optional message/certificate binding. |
| Replayed events | Idempotency constraints; safe duplicate response; credential validation. |
| Conflicting event mutation | Canonical immutable comparison and quarantine; never overwrite. |
| Card UID cloning | Treat UID as low assurance; monitor anomalies; support stronger application/card modes if business risk requires. |
| Admin privilege escalation | ASP.NET Core Identity hardening, MFA, policies, secure bootstrap, lockout, audit, authorization tests. |
| Local database theft/tampering | Restricted ACLs, service identity review, optional encryption/key protection, integrity checks, central conflict detection, minimized roster. |
| Secret disclosure in appsettings/logs | Development User Secrets, production secret store, log redaction, configuration scanning. |
| Installer tampering | Signed installer/binaries, trusted distribution, hash verification, least-privilege upgrade process. |
| SQL injection/data overexposure | EF parameterization, DTO boundaries, authorization, pagination/limits, least-privilege SQL principal. |
| CSRF/XSS/CORS mistakes | Antiforgery for cookie workflows, CSP, output encoding, no permissive credentialed CORS, endpoint authorization. |
| Clock manipulation | Capture server receipt time, skew thresholds/alerts, deterministic policy, audit both values. |
| Denial of service/queue exhaustion | Batch/request limits, rate limiting, disk monitoring, backoff, health/alerts, no silent deletion. |

## 4. Identity and authorization

### Admin users

Current baseline is ASP.NET Core Identity with confirmed accounts. Before production:

- Configure a real email/notification mechanism or an approved admin provisioning path.
- Require MFA for privileged roles.
- Define password, lockout, recovery, and session lifetime policies.
- Seed the first administrator through a controlled one-time procedure.
- Define policies rather than scattering role-name checks.
- Audit authentication and privileged administration events.

### Terminals

Every terminal must have a unique credential and server record. Candidate mechanisms include client certificates or a provisioned asymmetric key with short-lived tokens. Selection remains open. Requirements:

- Enrollment requires explicit administrator authorization.
- Private material is protected by Windows facilities/ACLs and is not copied fleet-wide.
- Credential can be rotated and revoked independently.
- Server derives terminal identity from credential, not request body.
- Replacement does not reuse the previous terminal identity without controlled recovery.

### Kiosk-to-reader pairing

Origin validation is necessary but insufficient because non-browser processes ignore CORS. Production design needs a short-lived pairing/session token established through local operator/admin action or installer-managed bootstrap. Event streaming is read-only to the paired kiosk; privileged diagnostics/configuration require stronger authorization.

## 5. Data protection

- Central connection strings and terminal secrets must leave committed appsettings before staging.
- IIS data-protection keys require a persistent ACL-protected location even for single-instance recovery.
- Reader credential/key and SQLite ACL ownership must be specified for the final service account.
- Card identifiers and employee data are personal/operational data; minimize, mask, retain, and export under approved policy.
- Encrypt central and synchronization transport. Loopback HTTPS approach is OD-06.

## 6. Logging and privacy

Never log:

- Full card identifier.
- Password, cookie, bearer token, certificate private key, pairing token, or recovery code.
- Full roster payload.
- Connection strings containing secrets.

Use event ID, terminal ID, site ID, outcome code, queue metrics, and a short safe card correlation where diagnosis requires it. Access to logs and exports is itself privileged.

## 7. Service account posture

The approved scaffold uses LocalSystem for the reader service, but this grants broad workstation privilege. Before production, validate whether a virtual service account or dedicated least-privilege local account can access the USB reader, certificate/key store, program-data directory, and loopback listener. If LocalSystem remains, record the risk acceptance and harden installer ACLs/update path.

## 8. Security headers and browser posture

Before release define and test:

- Content Security Policy compatible with Blazor/Radzen.
- HSTS and HTTPS redirection behind IIS.
- Secure, HttpOnly, SameSite cookie settings.
- Frame-ancestors/clickjacking policy.
- Referrer and permissions policies.
- CORS only for explicitly required central endpoints.
- Browser private-network/loopback access behavior under managed Edge/Chrome versions.

## 9. Security verification gates

- Threat model reviewed after terminal credential and loopback TLS decisions.
- Dependency vulnerability audit in CI.
- Static analysis and secret scan.
- Authorization negative tests for every privileged endpoint.
- CORS/origin/pairing tests from allowed and malicious origins.
- Terminal replay, revocation, cross-site, payload-limit, and conflict tests.
- Installer signature/ACL and service binding verification.
- Penetration test before broad rollout.
