# Product requirements document

**Product:** Check-in Attendance
**Version:** 0.1
**State:** Draft baseline
**Last updated:** 2026-08-09
**Primary deployment:** Taiwan, on-premises IIS and Windows kiosk PCs

## 1. Executive summary

Check-in Attendance is an offline-capable employee attendance system for sites that use USB contactless card readers. Employees present a card at a Windows kiosk and receive immediate confirmation. A local Windows service durably records each scan even when the central network is unavailable, then synchronizes it to a central ASP.NET Core application when connectivity returns. Administrators manage employees, card assignments, sites, terminals, attendance policies, corrections, and audit history through a server-rendered Blazor application.

The system treats raw card scans as immutable evidence. Human-readable attendance sessions are derived from those scans. Corrections are append-only audited adjustments, preserving the original evidence.

## 2. Problem statement

Organizations need reliable attendance capture at fixed locations where:

- Existing employee cards may use different contactless technologies.
- Network connectivity may be intermittent.
- The kiosk must acknowledge a scan immediately.
- Browser storage alone is too fragile for business-critical pending records.
- Administrators need centralized management, reporting, correction, and auditability.
- Duplicate delivery, delayed synchronization, device clock errors, and restarts must not silently corrupt attendance.

## 3. Product principles

1. **Record locally first.** A scan is acknowledged locally only after durable SQLite commit.
2. **Never destroy evidence.** Raw scans and corrections are append-only.
3. **Expect disconnection and duplication.** Offline operation and idempotent synchronization are normal flows.
4. **Make state obvious.** Users can distinguish locally recorded, centrally synchronized, rejected, and attention-needed outcomes.
5. **Minimize local personal data.** Cache only the roster required by the assigned site.
6. **Keep hardware replaceable.** Reader-specific code is isolated behind a stable abstraction.
7. **Audit privileged action.** Enrollment, card reassignment, correction, policy changes, and terminal administration are attributable.

## 4. Goals and success measures

### 4.1 Goals

- Capture card scans during central network outages without data loss under supported operating conditions.
- Provide immediate, accessible feedback for known and unknown cards.
- Synchronize pending events automatically and idempotently.
- Maintain a trustworthy audit history for scans, derivation, and corrections.
- Allow authorized administrators to operate a multi-site deployment from one central application.
- Support repeatable IIS, SQL Server, and Windows-service deployment.

### 4.2 Initial success measures

| Measure | Target for pilot |
| --- | --- |
| Local scan acknowledgment latency | p95 under 500 ms from reader observation to durable local confirmation |
| Online central acknowledgment | p95 under 2 seconds on the supported site network |
| Offline endurance | At least 7 days or 100,000 pending events per terminal, whichever occurs first |
| Duplicate synchronization | Zero duplicate raw events after repeated batch delivery |
| Crash/restart recovery | All committed pending events remain available after process and OS restart |
| Roster lookup | p95 under 100 ms locally |
| Accessibility | Production kiosk/admin critical paths meet WCAG 2.2 AA |
| Audit completeness | 100% of privileged corrections include actor, reason, target, and UTC timestamp |

Targets must be validated on selected production hardware before release.

## 5. Users and personas

### Employee

Presents a card and needs a clear result without navigating the application.

### Kiosk operator

Monitors connectivity and reader status, assists with unknown/rejected cards, and must not need administrative database access.

### Attendance manager

Reviews attendance, resolves exceptions, and creates reasoned corrections within assigned sites.

### System administrator

Manages sites, terminals, users, roles, policies, card assignments, deployment configuration, and system health.

### Auditor

Reads immutable scans, derived sessions, corrections, and administrative history without modifying them.

### Support technician

Diagnoses reader, service, queue, network, certificate, and synchronization health while minimizing access to employee data.

## 6. Scope

### 6.1 Minimum viable product

- One organization with multiple sites.
- Windows kiosk PCs and supported USB PC/SC readers.
- Installable kiosk PWA.
- Local durable scan queue and site roster cache.
- Automatic online/offline synchronization.
- Employee, card, site, terminal, and basic attendance-policy administration.
- Raw scan review and derived attendance sessions.
- Audited corrections.
- ASP.NET Core Identity with role/policy authorization.
- IIS single-instance central deployment and SQL Server.
- NSIS reader-service installer.
- Health/status diagnostics and structured logs.

### 6.2 Explicitly out of scope for MVP

- Payroll calculation or payroll-provider integration.
- Mobile phone NFC reading.
- Biometric identification.
- Physical access-control decisions or door unlocking.
- Treating card UID as strong authentication.
- Multi-tenant SaaS billing or tenant isolation.
- Active-active central-server scale-out.
- Native mobile applications.
- Arbitrary customer-defined workflow scripting.
- Full workforce scheduling and leave management.

## 7. Primary user journeys

### J-01 Online known-card scan

1. Employee presents a recognized card.
2. Reader service reads and durably records a new event.
3. Kiosk displays employee and local-recorded status immediately.
4. Reader service synchronizes the event.
5. Server accepts it, derives updated attendance, and returns a result.
6. Kiosk changes to synchronized success.

### J-02 Offline known-card scan

1. Central server is unreachable.
2. Employee presents a card present in the local roster.
3. Reader service stores the event in SQLite.
4. Kiosk shows employee, local timestamp, and “saved offline.”
5. After connectivity returns, the reader automatically synchronizes.
6. Any rejection or conflict becomes visible to operators/admins.

### J-03 Unknown card

1. Reader service stores the raw scan even if no local assignment exists.
2. Kiosk displays “card not recognized” without exposing the full identifier.
3. When synchronized, the central system applies current assignment/policy and records the outcome.
4. Authorized staff can investigate without modifying the raw event.

### J-04 Duplicate tap

1. The same card is observed repeatedly inside the configured window.
2. The reader/ingestion policy classifies the observations deterministically.
3. Raw evidence retention and attendance effects follow the approved duplicate policy.
4. The kiosk provides one understandable result rather than rapidly flickering states.

### J-05 Correction

1. Attendance manager locates a derived attendance issue.
2. Manager selects an allowed adjustment and provides a reason.
3. Server authorizes and appends the adjustment.
4. Attendance projection is recalculated.
5. Audit views retain the original scans and adjustment history.

### J-06 Terminal replacement/recovery

1. Administrator revokes the old terminal credential.
2. Support preserves or reconciles any pending local events.
3. Replacement terminal is enrolled with a new identity.
4. Site roster and policy are downloaded.
5. Health checks confirm readiness before use.

## 8. Functional requirements

### 8.1 Identity and administration

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-ADM-001 | The central application shall authenticate administrative users. | Must |
| FR-ADM-002 | The system shall authorize capabilities using policies for administrator, attendance manager, auditor, and read-only operator duties. | Must |
| FR-ADM-003 | Administrators shall manage sites and their time-zone/policy assignments. | Must |
| FR-ADM-004 | Administrators shall manage employees and active/inactive status. | Must |
| FR-ADM-005 | Administrators shall assign, replace, disable, and inspect card assignments with effective history. | Must |
| FR-ADM-006 | Administrators shall enroll, assign, revoke, and inspect terminals individually. | Must |
| FR-ADM-007 | Privileged changes shall record actor, UTC time, reason where applicable, and before/after context. | Must |

### 8.2 Reader and local recording

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-RDR-001 | The reader service shall discover and monitor the configured supported reader. | Must |
| FR-RDR-002 | Hardware access shall be isolated behind `ICardReader`. | Must |
| FR-RDR-003 | Each accepted observation shall receive a globally unique event ID and strictly increasing terminal sequence. | Must |
| FR-RDR-004 | The service shall commit the event to SQLite before publishing recorded success. | Must |
| FR-RDR-005 | Pending events shall survive service crash, OS restart, and application upgrade. | Must |
| FR-RDR-006 | The service shall expose loopback-only health, status, pairing, and event-stream interfaces. | Must |
| FR-RDR-007 | The service shall expose reader disconnected, database unavailable, queue pressure, credential invalid, and sync failure states. | Must |
| FR-RDR-008 | The service shall apply the configured duplicate-observation policy. | Must |

### 8.3 Kiosk

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-KSK-001 | The kiosk shall be installable and launch when central connectivity is unavailable after a successful installation/cache. | Must |
| FR-KSK-002 | The kiosk shall pair with the local reader service and detect version incompatibility. | Must |
| FR-KSK-003 | The kiosk shall show reader, local service, central network, and queue status. | Must |
| FR-KSK-004 | The kiosk shall distinguish locally saved, synchronized, unknown, rejected, conflict, and retrying outcomes. | Must |
| FR-KSK-005 | The kiosk shall display only privacy-approved employee information from the local roster. | Must |
| FR-KSK-006 | The kiosk shall recover from browser refresh, service restart, and network reconnection. | Must |
| FR-KSK-007 | Operator controls shall not grant central administrative privileges. | Must |

### 8.4 Synchronization and roster

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-SYN-001 | Every terminal shall authenticate with an individual revocable credential. | Must |
| FR-SYN-002 | The reader shall upload bounded batches using an explicitly versioned contract. | Must |
| FR-SYN-003 | Re-delivery of an identical event shall return duplicate/accepted semantics without creating another raw event. | Must |
| FR-SYN-004 | Reuse of an idempotency key with different immutable data shall return conflict and require attention. | Must |
| FR-SYN-005 | Responses shall contain an outcome for every submitted event. | Must |
| FR-SYN-006 | Retryable and terminal failures shall be distinguished. | Must |
| FR-SYN-007 | The reader shall retry with bounded exponential backoff and jitter. | Must |
| FR-SYN-008 | The reader shall obtain a site-scoped roster through cursor/version-based incremental synchronization. | Must |
| FR-SYN-009 | Roster updates shall be applied transactionally and shall not remove the durable event queue. | Must |
| FR-SYN-010 | Contract-version incompatibility shall fail safely with an actionable status. | Must |

### 8.5 Attendance and audit

| ID | Requirement | Priority |
| --- | --- | --- |
| FR-ATT-001 | The server shall store raw scans as immutable events. | Must |
| FR-ATT-002 | Attendance sessions/status shall be derived reproducibly from scans, policy, and adjustments. | Must |
| FR-ATT-003 | Derivation shall use device and server timestamps according to documented clock-trust policy. | Must |
| FR-ATT-004 | Corrections shall append an authorized adjustment with a mandatory reason. | Must |
| FR-ATT-005 | Rebuilding a projection from the same inputs and policy version shall produce the same result. | Must |
| FR-ATT-006 | Admins shall view raw events, derived records, sync outcome, terminal, and relevant audit history. | Must |
| FR-ATT-007 | Reports shall support site, employee, date range, and exception filtering. | Should |
| FR-ATT-008 | Approved export formats shall preserve time-zone and correction context. | Should |

## 9. Non-functional requirements

| ID | Requirement |
| --- | --- |
| NFR-REL-001 | No event acknowledged as locally recorded may be lost during supported process/OS restart scenarios. |
| NFR-REL-002 | Synchronization uses at-least-once delivery with idempotent server ingestion. |
| NFR-PERF-001 | Local acknowledgment and lookup meet the pilot targets in section 4.2 on qualified hardware. |
| NFR-SEC-001 | Central and loopback traffic use approved encryption/authentication before production. |
| NFR-SEC-002 | Least privilege applies to admin users, terminals, IIS identities, SQL access, and local file ACLs. |
| NFR-SEC-003 | Logs and diagnostics avoid full card identifiers, credentials, tokens, and unnecessary employee data. |
| NFR-PRV-001 | Offline roster data is site-scoped, minimized, encrypted/protected as approved, and expires under policy. |
| NFR-AUD-001 | Raw scans and audit entries are append-only under normal application permissions. |
| NFR-OPS-001 | Central and reader components expose distinct liveness and readiness signals. |
| NFR-OPS-002 | Deployment supports backup, upgrade, rollback, and queued-event preservation. |
| NFR-COMP-001 | Supported Windows, browser, SQL Server, reader, and card matrices are versioned release artifacts. |
| NFR-ACC-001 | Critical admin and kiosk flows meet WCAG 2.2 AA. |
| NFR-MNT-001 | Solution builds with warnings as errors and schema changes use reviewed migrations. |

## 10. Business rules requiring confirmation

The following rules are not yet approved and block their dependent features:

- Whether users choose check-in/check-out explicitly or the system alternates automatically.
- Duplicate-tap duration and whether suppressed observations remain visible as raw events.
- Maximum accepted device clock skew and server-time fallback behavior.
- How unknown cards scanned offline are resolved after a later card assignment.
- Whether attendance is recalculated retroactively when policy changes.
- Site-local day boundary, overnight shifts, grace periods, and missing-pair handling.
- Correction types and required approval levels.

## 11. Data and privacy

- The central database holds employee, card assignment, terminal, scan, attendance, correction, and audit data.
- Each reader caches only assignments required for its site and approved display fields.
- Card identifiers must be masked in UI/logs; storage representation remains an open security design detail.
- Retention periods must be defined for raw scans, derived attendance, audit entries, local synchronized records, and roster cache.
- Exports are privileged and auditable.

## 12. Release acceptance criteria

MVP is releasable only when:

1. A qualified physical reader completes online and offline known/unknown-card journeys.
2. Pending events survive forced service and OS restart tests.
3. Replaying batches creates no duplicate raw events; conflicting reuse is detected.
4. Kiosk accurately represents local versus central state through disconnect/reconnect.
5. Roster updates are transactional and privacy scope is verified.
6. Attendance projections and corrections pass deterministic scenario tests.
7. Role/policy authorization and terminal authentication pass negative tests.
8. IIS, SQL Server schema deployment, NSIS install/upgrade/uninstall, backup, and recovery are rehearsed.
9. Accessibility, performance, vulnerability, and operational readiness checks meet targets.
10. All production-blocking open decisions in `docs/project-status.md` are closed or explicitly waived by the product owner.

## 13. Risks

| Risk | Impact | Mitigation direction |
| --- | --- | --- |
| Browser blocks HTTPS-page access to local HTTP service | Kiosk cannot receive scans | Approve and test loopback HTTPS/certificate strategy early. |
| Card UID cloning | False identity claims | Treat UID as low-assurance identifier; document risk and support stronger card modes if required. |
| LocalSystem compromise/broad privilege | Larger workstation impact | Revisit least-privilege service account before production; harden ACLs and signed updates. |
| Device clock drift | Incorrect attendance | Capture server time, monitor skew, define trust policy, and surface exceptions. |
| Queue growth during long outage | Disk pressure | Capacity limits, health alerts, retention rules, and backpressure without deleting pending events. |
| Roster privacy on kiosk | Local disclosure | Site-scoped minimization, ACLs/encryption, expiry, and limited UI display. |
| Schema/contract upgrade mismatch | Synchronization outage | Version negotiation, backward compatibility window, staged rollout, and rollback tests. |
| Hardware/vendor SDK variability | Delayed integration | Qualify exact devices and licenses behind `ICardReader` before committing fleet purchases. |

## 14. Dependencies

- Supported .NET 10 runtime/hosting bundle.
- IIS and URL/certificate configuration.
- SQL Server selection, licensing, backup, and service account.
- Qualified USB reader and PC/SC/vendor driver stack.
- Modern managed Edge/Chrome browser with approved PWA/local-network policy.
- NSIS build environment and code-signing certificate.
- Organizational decisions for identity, privacy, retention, monitoring, and attendance policy.
