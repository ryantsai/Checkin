# Central API design

**State:** Proposed API; shared synchronization DTOs exist, endpoints do not

## 1. Conventions

- Base path `/api/v1` for the first released contract.
- HTTPS only outside local development.
- JSON uses stable explicit naming and string enum values unless compatibility requires current numeric values.
- Request/response DTOs live in `Attendance.Contracts` only when genuinely shared with .NET clients.
- Return RFC Problem Details for request/auth/system failures.
- Return per-event outcomes for a valid synchronization batch.
- Apply payload limits, timeouts, rate limits, authorization, and correlation IDs.
- Never return EF entities.

## 2. Proposed terminal endpoints

| Method/path | Purpose | Current status |
| --- | --- | --- |
| `POST /api/v1/terminal-enrollments/{code}/complete` | One-time terminal enrollment/credential issuance | Not implemented; auth design open |
| `GET /api/v1/terminals/me/configuration` | Assigned site, policy and supported protocol metadata | Not implemented |
| `POST /api/v1/sync/scan-events` | Submit bounded scan batch | Contract exists; endpoint absent |
| `GET /api/v1/sync/roster?cursor=...` | Incremental/full site roster | Not implemented |
| `POST /api/v1/terminals/me/health-reports` | Optional operational health summary | Not implemented |

Terminal identity is obtained from its credential. Request `TerminalId` is a consistency assertion and must match.

## 3. Scan batch request

The current DTO is the starting point:

```json
{
  "schemaVersion": 1,
  "terminalId": "7e548c7f-7419-48b9-a5d0-e831cb109a76",
  "events": [
    {
      "eventId": "663e79f8-d36d-449d-bf7a-668abce0d7c2",
      "siteId": "d33dc6e0-b54a-4cb1-af50-bc2a4101952a",
      "terminalId": "7e548c7f-7419-48b9-a5d0-e831cb109a76",
      "terminalSequence": 42,
      "cardIdentifier": "04A1B2C3",
      "eventType": "CardPresented",
      "occurredAt": "2026-08-09T08:43:12+08:00",
      "deviceUtcOffsetMinutes": 480
    }
  ]
}
```

Before release, prefer deriving the device offset from `occurredAt` or validate they agree. Consider batch ID/client version/capabilities as described in synchronization architecture.

## 4. Scan batch response

```json
{
  "schemaVersion": 1,
  "results": [
    {
      "eventId": "663e79f8-d36d-449d-bf7a-668abce0d7c2",
      "outcome": "Accepted",
      "reasonCode": null
    }
  ],
  "nextRosterCursor": "opaque-cursor"
}
```

Outcome semantics:

- `Accepted`: inserted now.
- `Duplicate`: identical immutable event already exists; safe terminal completion.
- `Rejected`: permanently invalid/not allowed; operator/admin attention as specified by reason.
- `Conflict`: idempotency key exists with different canonical content; security/data-integrity attention.

Reason codes are stable machine-readable values; localized explanations belong in clients/UI.

## 5. HTTP behavior

| Situation | Result |
| --- | --- |
| Invalid/revoked credential | 401/403 Problem Details; no per-event processing |
| Unsupported schema version | 400 or 426-style documented Problem Details with supported range |
| Oversized/invalid request | 400/413 Problem Details |
| Valid batch with event business outcomes | 200 with every event result |
| Rate limited | 429 with `Retry-After` |
| Temporary server/database failure | 503 Problem Details; client retries |

Do not redirect terminal API authentication failures to HTML login on ASP.NET Core 10.

## 6. Roster response

Roster contract should include:

- Schema/version and opaque cursor.
- Full-snapshot versus delta indicator.
- Site ID and generation time.
- Upserts with card lookup representation, employee ID, privacy-approved display fields, active/effective bounds.
- Tombstones for removals.
- Optional expiry/next refresh guidance.

The server must authorize the terminal's site and never accept arbitrary site selection.

## 7. Admin APIs

Admin Blazor may initially call application services in-process. Introduce HTTP endpoints only for a clear external/browser need. Any admin endpoint uses cookie/approved auth, antiforgery where applicable, policies, paging/filter limits, optimistic concurrency, audit, and Problem Details.

## 8. Observability

Log/measure endpoint, terminal/site, contract version, batch count, outcome counts, duration, status class, and correlation ID. Do not log card identifiers or event payload bodies.

## 9. API verification

- Contract serialization golden tests.
- Authentication/authorization negative tests.
- Request validation and payload limits.
- Database-constraint concurrency tests.
- Repeated/altered idempotency tests.
- Timeout and retry behavior.
- Backward compatibility tests for every supported version.
- OpenAPI snapshot once endpoints are mapped.
