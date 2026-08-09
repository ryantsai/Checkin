# Operational runbook

**State:** Draft; commands and escalation paths must be validated in staging

## 1. Health signals

### Current endpoints

- Central liveness: `/health/live`
- Reader liveness: `http://127.0.0.1:47621/health/live`
- Reader basic status: `http://127.0.0.1:47621/api/v1/reader/status`

These currently prove only basic host responsiveness. Target readiness adds database, reader, credential, queue, roster, and central reachability dimensions.

## 2. First-response principles

1. Protect pending events before repair actions.
2. Identify scope: one browser, one kiosk PC, one site, or central fleet.
3. Separate reader/local storage failures from central network/sync failures.
4. Record timestamps, terminal/site, software version, queue metrics, and safe correlation IDs.
5. Do not delete SQLite, re-enroll a terminal, rotate credentials, reinstall, or apply schema changes without an approved recovery procedure.

## 3. Kiosk shows local service unavailable

Check:

- Windows service state and recent service logs.
- Loopback health endpoint from the same PC.
- Expected port and loopback binding.
- Browser origin versus allowlist.
- Certificate/trust once HTTPS is implemented.
- Service version versus kiosk protocol version.

If service is stopped unexpectedly, preserve logs and start it once. Repeated crashes require escalation; do not loop restarts indefinitely.

## 4. Reader disconnected

Check:

- USB connection/power and Windows Device Manager.
- PC/SC smart-card service/approved vendor driver.
- Configured preferred reader name.
- Whether another process holds exclusive access.
- Service logs for disconnect/retry state.

Swapping hardware may change reader identity/behavior; use only qualified replacements.

## 5. Scans save locally but do not synchronize

Check:

- Central URL/DNS/TLS reachability.
- Terminal credential state/revocation.
- Central API health and SQL readiness.
- Pending count, oldest pending age, last attempt, response category.
- Contract/software compatibility.
- Clock skew and payload rejection reason.

Expected behavior is continued local capture while capacity remains. Escalate based on oldest pending age/capacity thresholds once defined.

## 6. SQLite/storage failure

Treat as scan-blocking because durable acknowledgment is unavailable.

Check disk free space, directory/file ACLs, service identity, file locks, migration status, and database integrity using approved tooling. Stop the service before offline repair/copy. Preserve the original file. Never replace it with an empty database until pending-event reconciliation is complete.

## 7. Synchronization conflict

A conflict means the same event ID or terminal sequence exists with different immutable data. Do not auto-resolve or overwrite. Preserve local and central records, quarantine the event, collect safe hashes/IDs, inspect terminal sequence restoration/cloning/tampering, and escalate to engineering/security.

## 8. Roster stale or expired

Confirm terminal site assignment, credential authorization, cursor response, last successful refresh, local transaction error, and central roster generation. If policy says expired roster blocks name display or scans, kiosk must make that explicit. Never manually edit roster rows.

## 9. Central application unavailable

Check IIS site/app pool, application logs, liveness/readiness, certificate/binding, data-protection access, SQL connectivity, recent deployment/migrations, disk/resources, and Windows event logs. Reader terminals should remain locally operational.

## 10. Database incident

- Stop unsafe writes/enter maintenance as required.
- Follow DBA-approved backup/restore/failover process.
- Record both EF migration histories and application version.
- After recovery, verify Identity, raw-event uniqueness constraints, adjustment data, and terminal synchronization.
- Expect terminals to resend unacknowledged events; idempotency must absorb them.

## 11. Service upgrade failure

- Preserve SQLite/config/credential data.
- Capture installer/service logs and installed versions.
- Roll back only to a schema-compatible binary.
- Validate loopback binding, migration, reader, queue, credential, and synchronization before returning kiosk to service.

## 12. Queue pressure

Target alerts:

- Pending count thresholds.
- Oldest pending age.
- SQLite size/free disk.
- Repeated failure category.
- Conflict/rejected event count.

Do not purge pending events. Restore connectivity/capacity or perform an approved secure export/recovery.

## 13. Evidence checklist

Collect without sensitive payloads:

- Incident start/detection/recovery times and timezone.
- Site/terminal IDs and software versions.
- Reader model/driver version.
- Queue counts/oldest age and roster version.
- Central/reader correlation IDs and status codes.
- Recent deployment/configuration changes.
- Relevant sanitized logs and health snapshots.

## 14. Post-incident

- Reconcile pending versus central raw event counts.
- Rebuild/verify affected attendance projections.
- Document root cause, impact, recovery, and prevention.
- Add regression/chaos/operational tests.
- Update this runbook and monitoring thresholds.
