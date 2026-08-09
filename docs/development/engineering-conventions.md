# Engineering conventions

## Architecture and feature organization

- Preserve dependency rules in `AGENTS.md`.
- Organize application/host behavior by cohesive feature (for example `Features/ScanSync`) instead of global `Controllers`, `Services`, or `Helpers` collections.
- Endpoint/component classes orchestrate; domain/application types make decisions.
- Introduce an interface at an architectural boundary or for meaningful substitution, not for every class.

## C# style

- Follow `.editorconfig`/formatter defaults; add an editorconfig when the team needs explicit deviations.
- Prefer file-scoped namespaces and primary constructors where readable.
- Use records for transport/value shapes and classes for identity-bearing mutable persistence models.
- Use meaningful domain names; avoid `Manager`, `Helper`, `Util`, and generic `ProcessAsync` when a precise verb exists.
- Validate invariants at construction/use-case boundaries.
- Prefer `DateTimeOffset` for instants arriving with offsets; normalize trusted persisted instants to UTC.
- Introduce `TimeProvider` for time windows, retry schedules, and business-time tests.
- Avoid synchronous blocking (`.Result`, `.Wait()`) in request, Blazor, and worker paths.

## Dependency injection

- Singleton: thread-safe stateless/shared infrastructure or explicitly synchronized coordinators.
- Scoped: request/unit-of-work services and standard contexts.
- Transient: lightweight stateless services.
- Hosted services are singleton; create a scope/factory for scoped dependencies.
- Validate options at startup when invalid configuration makes a host unsafe.

## EF Core

- Keep transactions inside application/infrastructure use cases, not UI components.
- Use database uniqueness constraints for idempotency/concurrency, not only pre-check queries.
- Project read models instead of loading broad tracked graphs.
- Paginate unbounded central queries.
- Avoid repository abstractions that merely duplicate `DbSet`; use ports for business-relevant persistence operations.
- Reader schema changes require upgrade tests with pending data.

## APIs and contracts

- Version process-boundary contracts deliberately.
- Use typed results or controllers consistently within a feature.
- Use Problem Details for boundary errors.
- Distinguish transport/system failure from per-event business outcomes.
- Validate size/count/string/time/schema constraints.
- Do not reuse persistence models as JSON DTOs.
- Add serialization compatibility tests before release.

## Blazor and UI

- Keep components focused on rendering, input, navigation, and orchestration.
- Long-lived Interactive Server circuits must not retain EF contexts/entities.
- Use Radzen consistently in admin screens; wrap repeated application-specific patterns in local components.
- JS interop is for browser capabilities and integration edges; contain it in testable services/modules.
- Kiosk state machines should be explicit rather than scattered booleans.

## Logging and telemetry

- Use structured templates: `logger.LogInformation("Synced {Count} events for {TerminalId}", count, terminalId)`.
- Select log levels intentionally; expected offline/retry states are not repeated errors.
- Include correlation/event/terminal/site identifiers where safe.
- Never log secrets, full card IDs, full roster entries, or request bodies containing them.
- Emit metrics for counts/durations/backlogs rather than parsing message text.

## Errors and resilience

- Do not catch exceptions only to log and rethrow at every layer.
- Translate expected domain/application failures into typed outcomes.
- Centralize unexpected API error handling.
- Retry only transient external failures; never blindly retry validation/auth/conflict errors.
- Respect shutdown cancellation and avoid long blocking startup.

## Tests

- Test public behavior and invariants, not private implementation details.
- Prefer real SQLite/SQL Server behavior for persistence semantics over EF InMemory.
- Name tests as behavior under condition and expected outcome.
- Every bug fix includes a regression test unless technically impossible and documented.

## Documentation and decisions

- Update current status when capability changes.
- Update API/data/config docs with contract/schema/config changes.
- Create/supersede ADRs for costly architectural reversals.
- Avoid claims of implemented functionality without code/test evidence.
