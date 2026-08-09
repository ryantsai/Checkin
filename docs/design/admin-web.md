# Admin web design

**State:** Target design; host and Identity shell implemented

## 1. Purpose

`Attendance.Server` is the central administrative application and API host. It runs as an ASP.NET Core 10 Blazor Web App under IIS, uses global Interactive Server rendering, Radzen components, ASP.NET Core Identity, and SQL Server.

Interactive Server is appropriate for connected administrative workflows. It is deliberately not the offline kiosk runtime.

## 2. Information architecture

### Dashboard

- Terminal online/degraded/offline summary.
- Pending-event age/count reported by terminals.
- Recent synchronization failures/conflicts.
- Attendance exceptions requiring review.
- Reader/roster/version rollout visibility.

### People and cards

- Employee search and lifecycle.
- Card assignment, replacement, suspension, and history.
- Site assignments and effective dates.

### Attendance

- Daily/site/employee views.
- Raw-event timeline and derived sessions.
- Exceptions, missing pairs, duplicates, clock skew, unknown cards.
- Audited adjustment workflow.
- Approved exports.

### Sites and terminals

- Site details, time zone, policy.
- Terminal enrollment, assignment, version, credential state, last health, queue status.
- Revoke/replace/recover workflows.

### Administration

- Users, roles/policies, access review.
- Attendance policies and versions.
- Audit trail and system configuration visibility.

## 3. Layout and interaction

- Persistent primary navigation with current-location indication.
- Responsive content optimized primarily for desktop/tablet administration.
- Radzen grids use server-side paging/filtering for potentially large data.
- Destructive/revocation actions require explicit confirmation and explain consequences.
- Forms preserve entered data after validation errors.
- Long-running operations show progress and produce an auditable completion/failure result.
- Status is conveyed by icon/text plus color.

## 4. Render and data-access patterns

- Use static/prerendered output where possible, then Interactive Server for Radzen/admin interaction.
- Components inject application/query services, not `DbContext` directly.
- Use `IDbContextFactory` in services invoked from long-lived Blazor circuits.
- Dispose per-operation contexts promptly.
- Avoid holding tracked EF entities in component state.
- Use DTO/view models tailored to screens.
- Cancellation and stale-result handling are required for rapidly changing filters.

## 5. Authorization matrix

Exact policy names are to be implemented, but design capabilities are:

| Capability | Administrator | Attendance manager | Auditor | Read-only operator |
| --- | --- | --- | --- | --- |
| View dashboard/terminal status | Yes | Site-scoped | Yes | Site-scoped |
| Manage users/authorization | Yes | No | No | No |
| Manage sites/terminals | Yes | No | Read | No |
| Manage employees/cards | Yes | Site-scoped | Read | No |
| View raw scans/attendance | Yes | Site-scoped | Yes | Site-scoped limited |
| Create correction | Yes | Site-scoped | No | No |
| Export | Policy-controlled | Policy-controlled | Policy-controlled | No |
| View audit | Yes | Relevant scope | Yes | No |

Server endpoints enforce every rule. `AuthorizeView` only improves presentation.

## 6. Error and concurrency behavior

- API failures use Problem Details internally and a safe user-facing message with correlation ID.
- Optimistic concurrency is required for mutable master data/policy records.
- If another admin changed a record, show the conflict and allow refresh/reapply; do not silently overwrite.
- Blazor circuit disconnect uses the existing reconnect surface and does not imply saved changes.
- Database/authorization failures never expose exception details outside Development.

## 7. Accessibility and localization

- WCAG 2.2 AA target.
- All workflows keyboard-operable with visible focus.
- Dialog focus is trapped/restored appropriately.
- Form controls have programmatic labels and inline/error-summary association.
- Data grids provide accessible names and alternatives for complex status content.
- Externalize user-facing strings before localization. Initial locale and Traditional Chinese requirements remain a product decision.
- Show site-local time with zone/offset where ambiguity matters; retain UTC in audit/export formats.

## 8. Current implementation delta

Implemented: host, Radzen registration/theme, Interactive Server, Identity UI/schema, LocalDB, liveness endpoint. Not implemented: navigation/features above, policies, master data, operational dashboard, exports, production email/MFA/bootstrap, API surface, browser tests.

## 9. Required tests

- Identity login, confirmation/provisioning, lockout, MFA, recovery.
- Authorization negative tests for every page and endpoint.
- CRUD validation/concurrency for master data.
- Correction audit/permission scenarios.
- Blazor reconnect and error boundaries.
- Grid paging/filtering against realistic data.
- Keyboard, screen-reader, contrast, zoom, and automated accessibility checks.
