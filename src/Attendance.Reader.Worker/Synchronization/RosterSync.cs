using System.Net;
using System.Net.Http.Json;
using Attendance.Contracts.Synchronization;
using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.Synchronization;

public sealed class ReaderRosterRepository(
    IDbContextFactory<ReaderDbContext> dbContextFactory,
    IOptions<ReaderIdentityOptions> identityOptions,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    public async Task ApplyAsync(RosterSyncResponse response, CancellationToken cancellationToken = default)
    {
        var identity = identityOptions.Value;
        if (response.TerminalId != identity.TerminalId || response.SiteId != identity.SiteId || string.IsNullOrWhiteSpace(response.Cursor))
        {
            throw new InvalidOperationException("Roster response identity or cursor does not match the configured terminal.");
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (response.FullSnapshot)
        {
            var existing = await dbContext.CachedCardAssignments.Where(item => item.SiteId == identity.SiteId).ToListAsync(cancellationToken);
            dbContext.CachedCardAssignments.RemoveRange(existing);
        }

        foreach (var tombstone in response.Tombstones)
        {
            var matching = await dbContext.CachedCardAssignments.Where(item => item.SiteId == identity.SiteId && (item.AssignmentId == tombstone.AssignmentId || item.CardIdentifier == tombstone.CardIdentifier)).ToListAsync(cancellationToken);
            dbContext.CachedCardAssignments.RemoveRange(matching);
        }

        foreach (var assignment in response.Assignments)
        {
            var cardIdentifier = NormalizeCardIdentifier(assignment.CardIdentifier);
            if (cardIdentifier is null || assignment.EmployeeId == Guid.Empty || assignment.AssignmentId == Guid.Empty)
            {
                throw new InvalidOperationException("Roster contains an invalid card assignment.");
            }

            var existing = await dbContext.CachedCardAssignments.SingleOrDefaultAsync(item => item.CardIdentifier == cardIdentifier, cancellationToken);
            if (existing is null)
            {
                dbContext.CachedCardAssignments.Add(new CachedCardAssignment
                {
                    AssignmentId = assignment.AssignmentId,
                    CardIdentifier = cardIdentifier,
                    EmployeeId = assignment.EmployeeId,
                    SiteId = identity.SiteId,
                    DisplayName = assignment.DisplayName.Trim(),
                    IsActive = assignment.IsActive,
                    RosterVersion = response.Cursor,
                    EffectiveFromUtc = assignment.EffectiveFromUtc,
                    EffectiveToUtc = assignment.EffectiveToUtc
                });
            }
            else
            {
                existing.AssignmentId = assignment.AssignmentId;
                existing.EmployeeId = assignment.EmployeeId;
                existing.SiteId = identity.SiteId;
                existing.DisplayName = assignment.DisplayName.Trim();
                existing.IsActive = assignment.IsActive;
                existing.RosterVersion = response.Cursor;
                existing.EffectiveFromUtc = assignment.EffectiveFromUtc;
                existing.EffectiveToUtc = assignment.EffectiveToUtc;
            }
        }

        var state = await dbContext.RosterStates.SingleOrDefaultAsync(item => item.SiteId == identity.SiteId, cancellationToken);
        if (state is null)
        {
            state = new RosterState { Id = 1, SiteId = identity.SiteId };
            dbContext.RosterStates.Add(state);
        }

        state.Cursor = response.Cursor;
        state.RosterVersion = response.Cursor;
        state.GeneratedAtUtc = response.GeneratedAtUtc;
        state.LastRefreshAtUtc = clock.GetUtcNow();
        state.ExpiresAtUtc = response.ExpiresAtUtc;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<(RosterState? State, IReadOnlyList<CachedCardAssignment> Assignments)> GetAsync(string? search, int limit, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        var now = clock.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var siteId = identityOptions.Value.SiteId;
        var query = dbContext.CachedCardAssignments.Where(item =>
            item.SiteId == siteId
            && item.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var normalized = search.Trim().ToUpperInvariant();
            query = query.Where(item => item.CardIdentifier.Contains(normalized) || item.DisplayName.Contains(search.Trim()));
        }

        var assignments = (await query.OrderBy(item => item.DisplayName).ToListAsync(cancellationToken))
            .Where(item => item.EffectiveFromUtc <= now
                && (item.EffectiveToUtc is null || item.EffectiveToUtc.Value > now))
            .Take(limit)
            .ToArray();
        var state = await dbContext.RosterStates.SingleOrDefaultAsync(item => item.SiteId == siteId, cancellationToken);
        return (state, assignments);
    }

    public async Task<CachedCardAssignment?> FindByCardAsync(string cardIdentifier, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeCardIdentifier(cardIdentifier);
        if (normalized is null)
        {
            return null;
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var assignment = await dbContext.CachedCardAssignments.SingleOrDefaultAsync(item =>
            item.SiteId == identityOptions.Value.SiteId
            && item.CardIdentifier == normalized
            && item.IsActive, cancellationToken);
        return assignment is not null
            && assignment.EffectiveFromUtc <= now
            && (assignment.EffectiveToUtc is null || assignment.EffectiveToUtc.Value > now)
            ? assignment
            : null;
    }

    private static string? NormalizeCardIdentifier(string value)
    {
        var normalized = value.Trim().ToUpperInvariant();
        return normalized.Length is < 1 or > 128 || normalized.Any(character => !(char.IsLetterOrDigit(character) || character is ':' or '_' or '.' or '/' or '-')) ? null : normalized;
    }
}

public sealed record RosterTransportResult(bool Succeeded, bool Retryable, RosterSyncResponse? Response, string? FailureCode, TimeSpan? RetryAfter = null);

public sealed class RosterSyncClient(
    IHttpClientFactory httpClientFactory,
    IOptions<ReaderIdentityOptions> identityOptions,
    ILogger<RosterSyncClient> logger) : IRosterSyncClient
{
    public async Task<RosterTransportResult> DownloadAsync(string? cursor, CancellationToken cancellationToken = default)
    {
        var query = string.IsNullOrWhiteSpace(cursor) ? string.Empty : $"?cursor={Uri.EscapeDataString(cursor)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/v1/sync/roster{query}");
        if (!string.IsNullOrWhiteSpace(identityOptions.Value.Credential))
        {
            request.Headers.TryAddWithoutValidation("X-Terminal-Credential", identityOptions.Value.Credential);
        }
        request.Headers.TryAddWithoutValidation("X-Terminal-Id", identityOptions.Value.TerminalId.ToString());

        try
        {
            using var response = await httpClientFactory.CreateClient("central").SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var payload = await response.Content.ReadFromJsonAsync<RosterSyncResponse>(cancellationToken: cancellationToken);
                return payload is null ? new(false, true, null, "empty_roster_response") : new(true, false, payload, null);
            }

            var retryable = response.StatusCode is HttpStatusCode.RequestTimeout or (HttpStatusCode)429 || (int)response.StatusCode >= 500;
            return new(false, retryable, null, $"http_{(int)response.StatusCode}", response.Headers.RetryAfter?.Delta);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(false, true, null, "central_timeout");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Central roster synchronization request failed");
            return new(false, true, null, "central_unreachable");
        }
    }
}

public interface IRosterSyncClient
{
    Task<RosterTransportResult> DownloadAsync(string? cursor, CancellationToken cancellationToken = default);
}

public sealed class RosterSyncWorker(
    ReaderRosterRepository repository,
    IRosterSyncClient client,
    RosterSyncCoordinator coordinator,
    IOptions<ReaderRemoteServerOptions> remoteOptions,
    ReaderSyncHealth syncHealth,
    ILogger<RosterSyncWorker> logger,
    TimeProvider? timeProvider = null) : BackgroundService
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var state = await repository.GetAsync(null, 1, stoppingToken);
                var result = await client.DownloadAsync(state.State?.Cursor, stoppingToken);
                if (result.Succeeded && result.Response is not null)
                {
                    await repository.ApplyAsync(result.Response, stoppingToken);
                    syncHealth.ReportRoster(true);
                }
                else if (result.Retryable)
                {
                    syncHealth.ReportRoster(false);
                }

                var delay = result.Retryable ? result.RetryAfter ?? TimeSpan.FromSeconds(30) : remoteOptions.Value.RosterRefreshInterval;
                var waitTask = coordinator.WaitAsync(stoppingToken).AsTask();
                var delayTask = Task.Delay(delay, clock, stoppingToken);
                await Task.WhenAny(waitTask, delayTask);
                if (waitTask.IsCompletedSuccessfully)
                {
                    coordinator.ConsumeRequest();
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unexpected roster synchronization failure");
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }
}
