# Operational runbook

**State:** Development/staging draft; commands and escalation paths require validation on approved Windows hosts
**Last reviewed:** 2026-08-10

## 1. Health signals

### Central

- Liveness: `GET /health/live`.
- Central readiness/SQL and business health are not currently exposed as a separate endpoint; use application/SQL logs and a non-destructive authenticated query during staging.

### Reader

- Liveness: `GET http://127.0.0.1:47621/health/live`.
- Detailed snapshot: `GET /api/v1/reader/status` (optional `X-Reader-Pairing-Token` only when configured).
- Snapshot reports `ReadyToRecord`, storage writable, reader name/state, scan/manual pending counts and oldest age, central sync state/last success, roster state/cursor/refresh/expiry, protocol version, and UTC generation time.
- SignalR stream: `/hubs/card-events`; it is currently broadcast to connected clients and not restricted to a paired audience.

`/health/live` proves host responsiveness only. A reader can be liveness-healthy but unable to record when SQLite or the adapter is unavailable.

## 2. First-response principles

1. Protect pending SQLite events before repair actions.
2. Scope the incident: one browser, one kiosk PC, one site, or central fleet.
3. Separate local storage/reader faults from central network/synchronization faults.
4. Record UTC timestamps, terminal/site IDs, software version, queue counts/oldest age, roster cursor/version, and safe correlation IDs.
5. Do not delete SQLite, reset terminal sequence, replace config/credential, re-enroll, reinstall, or apply migrations without an approved recovery procedure.

## 3. Kiosk cannot reach local service

Check service state/logs, loopback binding/port, browser origin against exact `LocalApi:AllowedOrigins`, reader and kiosk protocol versions, and (once enabled) certificate/private-network browser trust. If pairing is configured, verify the short-lived/session mechanism; the checked-in static header is only a development seam. Preserve logs before repeated restart attempts.

## 4. Reader is unavailable

The current `CardReader:Mode=Pcsc` implementation intentionally reports unavailable. Do not classify this as a driver failure until a supported model/library is qualified. For a qualified adapter, check USB/power, Device Manager, Windows PC/SC service/vendor driver, preferred-reader name, exclusive access, and adapter reconnect logs. In development, use `CardReader:Mode=Test` and `POST /api/v1/reader/test/cards` only with an explicitly paired local client.

## 5. Scans save locally but do not synchronize

Check `Queue.PendingCount`, oldest pending age, `RemoteServer:BaseUrl` DNS/TLS reachability, terminal credential state, central liveness/SQL, response reason/status, and clock skew. Expected behavior is continued local capture while SQLite/reader are ready and capacity remains. The scan/manual workers retry transport timeouts, 408, 429, and 5xx; revoked/invalid/conflict outcomes are terminal and require intervention. Never purge pending rows.

## 6. Roster stale or expired

Inspect `Roster` state/cursor/refresh/expiry in the reader status, terminal site/credential, central roster changes, and `GET /api/v1/reader/roster`. Request an on-demand refresh with `POST /api/v1/reader/roster/sync`; do not edit cached assignments manually. A central roster response is applied transactionally and the cursor advances only after the apply succeeds.

## 7. Manual entry problem

The kiosk writes to reader SQLite first through `/api/v1/reader/manual-attendance`; inspect manual queue status and reason. Central upload later uses stable `ManualEntryId`. For central admin entry, verify `CreateCorrection` authorization, active employee/site assignment, effective time, reason, and terminal site binding. Identical retries are duplicates; changed payloads with the same ID are conflicts.

## 8. SQLite/storage failure

Treat this as scan-blocking because local durable acknowledgement is unavailable. Check disk space, ACL/service identity, path traversal/configuration, file locks, migration status, and integrity with approved tools. Stop the worker before offline copy/repair, preserve the original database, and use a consistent SQLite backup/checkpoint strategy. Never replace it with an empty database or reset sequence before pending-event reconciliation.

## 9. Synchronization conflict

A conflict means an event ID or `(TerminalId, TerminalSequence)` already exists with different immutable data. Do not overwrite or auto-resolve. Preserve local/central evidence and safe hashes/IDs, inspect sequence restoration/terminal cloning/clock behavior, and escalate to engineering/security.

## 10. Central application unavailable

Check IIS/app-pool and application logs, `/health/live`, HTTPS binding/host filtering, data-protection key access, SQL connectivity/migrations, disk/resources, and Windows event logs. Reader terminals should continue local capture; monitor backlog and oldest age. Do not auto-migrate production SQL at process startup.

## 11. Database incident

Follow DBA-approved backup/restore/failover. Record both EF migration histories and release artifact/checksum. After recovery verify Identity, raw-event uniqueness, terminal credential state, roster changes, projection work items, and manual-entry idempotency. Expect terminals to resend unacknowledged events; central idempotency should return duplicates.

## 12. Service upgrade failure

Preserve ProgramData SQLite/config/credential material and installer logs. Roll back only to a schema/contract-compatible binary; never downgrade by deleting the database. Validate loopback binding, migration, adapter, local test/manual write, queue lease, roster refresh, credential, and central sync before returning a kiosk to service.

## 13. Queue pressure

Alert targets (values not yet approved): pending scan/manual count, oldest pending age, SQLite size/free disk, repeated transport failures, rejected/conflict count, and roster expiry. Restore connectivity/capacity or perform an approved secure export/recovery; never purge pending/conflict evidence.

## 14. Evidence and post-incident

Collect incident start/detection/recovery UTC times, site/terminal/software, qualified reader model/driver, queue counts/age, roster cursor/version, central/reader status codes, deployment/config changes, and sanitized logs. Reconcile pending versus central events, rebuild/verify affected projections, document root cause/impact/recovery, add regression or chaos tests, and update this runbook/monitoring thresholds.
