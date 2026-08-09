using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.Persistence;
using Attendance.Reader.Worker.Scanning;
using Attendance.Reader.Worker.Synchronization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.LocalApi;

public static class ReaderApiEndpoints
{
    public static IEndpointRouteBuilder MapReaderApi(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/reader");
        group.AddEndpointFilter<PairingTokenEndpointFilter>();
        group.MapGet("/status", GetStatusAsync);
        group.MapPost("/manual-attendance", RecordManualAsync);
        group.MapPost("/manual-entry", RecordManualAsync);
        group.MapGet("/roster", GetRosterAsync);
        group.MapPost("/roster/sync", TriggerRosterSync);
        group.MapPost("/test/cards", RecordTestCardAsync);
        return endpoints;
    }

    private static async Task<Ok<ReaderStatusSnapshot>> GetStatusAsync(
        ReaderStatusService statusService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await statusService.GetSnapshotAsync(cancellationToken));

    private static async Task<Results<Ok<ManualAttendanceLocalResponse>, BadRequest<ManualAttendanceLocalResponse>>> RecordManualAsync(
        ManualAttendanceInput input,
        IScanRecorder recorder,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var result = await recorder.RecordManualAsync(input.EmployeeId, input.Action ?? string.Empty, input.OccurredAt ?? clock.GetUtcNow(), input.Reason ?? string.Empty, cancellationToken);
        var response = new ManualAttendanceLocalResponse(result.ManualEntryId, result.IsStoredLocally, result.IsDuplicate, result.FailureCode is null ? "pending" : "failed_local_storage", result.FailureCode);
        return result.IsStoredLocally ? TypedResults.Ok(response) : TypedResults.BadRequest(response);
    }

    private static async Task<Ok<RosterLocalResponse>> GetRosterAsync(
        string? search,
        int? limit,
        ReaderRosterRepository roster,
        CancellationToken cancellationToken)
    {
        var result = await roster.GetAsync(search, limit ?? 100, cancellationToken);
        return TypedResults.Ok(new RosterLocalResponse(
            result.State?.Cursor,
            result.State?.RosterVersion,
            result.State?.LastRefreshAtUtc,
            result.State?.ExpiresAtUtc,
            result.Assignments.Select(item => new RosterLocalAssignment(
                item.AssignmentId,
                item.EmployeeId,
                item.DisplayName,
                item.IsActive,
                item.EffectiveFromUtc,
                item.EffectiveToUtc,
                MaskCardIdentifier(item.CardIdentifier))).ToArray()));
    }

    private static IResult TriggerRosterSync(RosterSyncCoordinator coordinator)
    {
        coordinator.RequestSync();
        return Results.Accepted(value: new { status = "requested" });
    }

    private static string MaskCardIdentifier(string identifier)
    {
        if (identifier.Length <= 4)
        {
            return new string('*', identifier.Length);
        }

        return new string('*', identifier.Length - 4) + identifier[^4..];
    }

    private static async Task<Results<Ok<TestCardResponse>, BadRequest<TestCardResponse>>> RecordTestCardAsync(
        TestCardInput input,
        IOptions<CardReaderOptions> options,
        IScanRecorder recorder,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (!options.Value.Mode.Equals("Test", StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.BadRequest(new TestCardResponse(Guid.Empty, false, "test_mode_disabled", null));
        }

        var result = await recorder.RecordObservationAsync(
            new Attendance.Reader.Abstractions.CardObservation(
                input.CardIdentifier ?? string.Empty,
                input.ReaderName ?? "Simulated test reader",
                input.ObservedAt ?? clock.GetUtcNow()),
            cancellationToken);
        var response = new TestCardResponse(result.EventId, result.IsStoredLocally, result.FailureCode, result.TerminalSequence);
        return result.IsStoredLocally ? TypedResults.Ok(response) : TypedResults.BadRequest(response);
    }
}

public sealed class PairingTokenEndpointFilter(IOptions<ReaderLocalApiOptions> options) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (!ReaderLocalApiSecurity.HasValidPairingToken(context.HttpContext, options.Value.PairingToken))
        {
            return Results.Unauthorized();
        }

        return await next(context);
    }
}

public sealed record ManualAttendanceInput(Guid EmployeeId, string? Action, DateTimeOffset? OccurredAt, string? Reason);

public sealed record ManualAttendanceLocalResponse(Guid EntryId, bool LocallyStored, bool IsDuplicate, string CentralSyncState, string? FailureCode);

public sealed record RosterLocalResponse(string? Cursor, string? RosterVersion, DateTimeOffset? LastRefreshAtUtc, DateTimeOffset? ExpiresAtUtc, IReadOnlyCollection<RosterLocalAssignment> Assignments);

public sealed record RosterLocalAssignment(
    Guid AssignmentId,
    Guid EmployeeId,
    string DisplayName,
    bool IsActive,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc,
    string? MaskedCardIdentifier = null);

public sealed record TestCardInput(string? CardIdentifier, DateTimeOffset? ObservedAt, string? ReaderName);

public sealed record TestCardResponse(Guid EventId, bool LocallyStored, string? FailureCode, long? TerminalSequence);
