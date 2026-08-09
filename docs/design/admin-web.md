# Admin web design

**State:** Host/services and API surface implemented; feature screens and production hardening pending
**Last reviewed:** 2026-08-10

## 1. Purpose

`Attendance.Server` is the central ASP.NET Core 10 Blazor Web App and API host. It uses global Interactive Server rendering, Radzen components/theme, ASP.NET Core Identity, and SQL Server through separate Identity and attendance EF contexts. It is intentionally not the offline kiosk runtime.

## 2. Current host and application services

- `Program.cs` registers Interactive Server/Radzen, Problem Details, health checks, Identity cookies, role-based policies, and `AddAttendanceSqlServer`.
- `AdminQueryService` can return dashboard counts, terminal presence, attendance sessions, exceptions, audit rows, and masked card assignments through DTOs.
- Feature services cover employees, sites and versioned policy administration, effective card assignments/roster changes, terminal registration/credential issue/revocation, manual attendance, append-only corrections, scan ingestion, deterministic projection rebuild, and durable attendance projection reconciliation.
- Identity administration services list/create/deactivate users, link employees, ensure roles, assign roles, and append audit entries.
- Current feature routes include `/` dashboard, `/attendance` review/reconcile/manual correction, `/people`, `/sites`, `/administration/users`, and `/audit`, each with policy attributes and Radzen grids/forms. They are MVP screens with limited paging/filtering and no browser/accessibility test suite; navigation links alone are not a substitute for those tests.

## 3. Central API surface

| Method/path | Policy/authentication | Purpose |
| --- | --- | --- |
| `POST /api/v1/sync/scan-events` | Anonymous route with `X-Terminal-Credential`; validator binds request terminal | Bounded version-1 scan ingestion and per-event idempotent outcomes |
| `GET /api/v1/sync/roster?cursor=` | Anonymous route with `X-Terminal-Id` + `X-Terminal-Credential` | Full or cursor-delta site roster |
| `POST /api/v1/manual-attendance-entries` | Admin cookie with CreateCorrection policy or site-bound terminal headers | Central idempotent manual entry |
| `POST /api/v1/attendance/projections/reconcile` | `ReconcileAttendance` (Administrator / Attendance manager) + antiforgery | Process pending/failed projection work |
| `POST /api/v1/attendance/projections/rebuild` | `ReconcileAttendance` (Administrator / Attendance manager) + antiforgery | Deterministically rebuild a scoped employee/site/date or projection-key slice |
| `GET/POST /api/v1/sites/{siteId}/attendance-policies` | ViewAttendance / ManageSites + antiforgery for writes | List or create a draft/active policy version |
| `POST /api/v1/attendance-policies/{policyId}/activate` | `ManageSites` + antiforgery | Activate an immutable policy version and retire the prior active version |
| `GET /api/v1/attendance/corrections/{targetType}/{targetId}` | `ViewAttendance` | List effective append-only corrections for a target |
| `POST /api/v1/attendance/corrections` | `CreateCorrection` + antiforgery | Append an audited correction with mandatory reason and optional supersession |
| `POST /api/v1/attendance/corrections/{adjustmentId}/reverse` | `CreateCorrection` + antiforgery | Append an audited reversal without editing prior adjustment/raw evidence |
| `GET/POST /api/v1/employees` | ManagePeople | Search/create employees |
| `GET/POST /api/v1/sites` | ViewAttendance / ManageSites | List/create sites and default policy |
| `POST /api/v1/terminals` | ManageSites | Register a terminal |
| `POST/DELETE /api/v1/terminals/{id}/credentials` | ManageSites | Issue or revoke an individual credential |
| `POST /api/v1/card-assignments` | ManagePeople | Create effective-dated card assignment and roster change |
| `GET /health/live` | Anonymous | Central host liveness |

Synchronization/manual routes intentionally use `AllowAnonymous` at the ASP.NET endpoint layer so terminal credentials can be validated without cookie redirects; admin policy/correction/rebuild routes require cookie policies and antiforgery. All routes return Problem Details or typed outcomes. Credential headers and plain-text issuance are an MVP boundary pending the terminal credential/enrollment ADR; production transport must be TLS and protected configuration.

## 4. Information architecture target

### Dashboard

Terminal online/degraded/offline summary, projection backlog age/count, open sessions, unresolved exceptions, and recent audit activity. `/` renders these cards from `AdminQueryService`; production monitoring thresholds and richer synchronization detail are pending.

### People and cards

Employee search/lifecycle, effective-dated card assignment/reassignment/history, and site assignments. Current API supports create/search employees and create card assignments; update/end/history UI is pending.

### Attendance

Daily/site/employee sessions, raw-event timeline, exceptions, duplicate/unknown/clock-skew review, manual entries, and authorized append-only corrections. `/attendance` renders sessions/exceptions and an audited manual check-in/check-out form; the API supports generic correction/reversal/supersession and a scoped deterministic rebuild. Resolution actions, exports, and golden policy scenarios remain.

### Sites and terminals

Site/time zone/policy, terminal registration, credential issue/revoke, site binding, and presence/sequence state. `/sites` renders site/terminal summaries and one-time credential issuance/revocation; policy versions can be created/activated through the API. Enrollment, health reports, site edits/deactivation, and replacement workflow remain.

### Administration and audit

Identity users, roles, employee links, and audit trail. `/administration/users` and `/audit` render identity/audit views; production bootstrap, invite/email flow, MFA enforcement, and access-review workflows remain.

## 5. Authorization matrix

Server policies currently map to these roles:

| Policy/capability | Administrator | Attendance manager | Auditor | Read-only operator |
| --- | --- | --- | --- | --- |
| `ManageUsers` | Yes | No | No | No |
| `ManageSites` | Yes | No | No | No |
| `ManagePeople` | Yes | Yes | No | No |
| `ViewAttendance` | Yes | Yes | Yes | Yes |
| `ReconcileAttendance` | Yes | Yes | No | No |
| `CreateCorrection` | Yes | Yes | No | No |
| `ViewAudit` | Yes | No | Yes | No |

These role policies are registered in `Program.cs`; site scoping and the complete admin UI journey are not yet enforced/tested. `AuthorizeView` controls presentation only—every admin route must retain server-side policy authorization.

## 6. Render and data-access patterns

- Components use application/query services and DTOs, not EF contexts or entities directly.
- Services use `IDbContextFactory` for Blazor circuits and return bounded DTO collections.
- Interactive Server reconnect UI is present; a disconnected circuit never implies a saved mutation.
- Radzen components/theme are registered globally. Feature screens should use server-side paging/filtering and keep status understandable by text/icon plus color.

## 7. Security and error behavior

- Identity cookie flows use antiforgery and redirect-to-login for component pages; API terminal routes return Problem Details instead of HTML login redirects.
- State-changing admin API routes, including projection reconciliation, carry endpoint antiforgery metadata in addition to policy authorization; terminal credential routes remain header-authenticated and anonymous at endpoint mapping.
- Management mutations append audit entries where implemented. Raw scans are never updated/deleted by current services.
- User-facing production errors must not expose exception details; request limits, rate limiting, correlation IDs, CSP/security headers, MFA, and secret/data-protection configuration remain deployment work.
- Terminal credential issuance returns plaintext once; do not log or persist it in appsettings. Current development appsettings contain LocalDB and permissive host defaults and are not production settings.

## 8. Accessibility and tests

Target WCAG 2.2 AA: keyboard operation, visible focus, labels/error summaries, focus-safe dialogs, accessible grids, zoom/contrast/reduced motion, and site-local times with explicit zones. Admin `.resx` resources, `AdminCultureService`, browser-language fallback, and a persisted `localStorage` selector now provide 202-key parity for English (`en-US`), Traditional Chinese (`zh-TW`), and Japanese (`ja-JP`) across the current feature pages. The latest Playwright evidence covers kiosk smoke flows only; authenticated admin browser, axe, screen-reader, text-fit, and Blazor reconnect reviews remain unverified. Add API authorization-negative, idempotency/concurrency, CRUD validation, correction audit, Identity/MFA, fallback/persistence, and browser/axe tests before declaring admin capability complete.
