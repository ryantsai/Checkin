using System.Net;
using System.Net.Http.Json;
using Attendance.Contracts.Synchronization;
using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.Persistence;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.Synchronization;

public sealed record SyncTransportResult(
    bool Succeeded,
    bool Retryable,
    SyncScanEventsResponse? Response,
    string? FailureCode,
    TimeSpan? RetryAfter = null);

public interface IScanEventsSyncClient
{
    Task<SyncTransportResult> UploadAsync(
        Guid terminalId,
        IReadOnlyCollection<QueuedScanEvent> events,
        CancellationToken cancellationToken = default);
}

public sealed class ScanEventsSyncClient(
    IHttpClientFactory httpClientFactory,
    IOptions<ReaderRemoteServerOptions> remoteOptions,
    IOptions<ReaderIdentityOptions> identityOptions,
    ILogger<ScanEventsSyncClient> logger) : IScanEventsSyncClient
{
    public async Task<SyncTransportResult> UploadAsync(
        Guid terminalId,
        IReadOnlyCollection<QueuedScanEvent> events,
        CancellationToken cancellationToken = default)
    {
        var options = remoteOptions.Value;
        var request = new SyncScanEventsRequest(
            1,
            terminalId,
            events.Select(item => new ScanEventDto(
                item.Id,
                item.SiteId,
                item.TerminalId,
                item.TerminalSequence,
                item.CardIdentifier,
                item.EventType,
                item.OccurredAt,
                item.DeviceUtcOffsetMinutes)).ToArray());

        try
        {
            using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "api/v1/sync/scan-events")
            {
                Content = JsonContent.Create(request)
            };
            AddCredential(requestMessage, identityOptions.Value.Credential);
            requestMessage.Headers.TryAddWithoutValidation("X-Terminal-Id", terminalId.ToString());
            var client = httpClientFactory.CreateClient("central");
            using var response = await client.SendAsync(requestMessage, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var payload = await response.Content.ReadFromJsonAsync<SyncScanEventsResponse>(cancellationToken: cancellationToken);
                return payload is null
                    ? new(false, true, null, "empty_sync_response")
                    : new(true, false, payload, null);
            }

            var retryable = response.StatusCode is HttpStatusCode.RequestTimeout or (HttpStatusCode)429 || (int)response.StatusCode >= 500;
            var retryAfter = response.Headers.RetryAfter?.Delta;
            return new(false, retryable, null, $"http_{(int)response.StatusCode}", retryAfter);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(false, true, null, "central_timeout");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Central scan synchronization request failed");
            return new(false, true, null, "central_unreachable");
        }
    }

    private static void AddCredential(HttpRequestMessage request, string? credential)
    {
        if (!string.IsNullOrWhiteSpace(credential))
        {
            request.Headers.TryAddWithoutValidation("X-Terminal-Credential", credential);
        }
    }
}

public sealed class ScanEventsSyncWorker(
    ReaderQueueRepository queue,
    IScanEventsSyncClient client,
    IOptions<ReaderRemoteServerOptions> remoteOptions,
    IOptions<ReaderIdentityOptions> identityOptions,
    ReaderSyncHealth syncHealth,
    ILogger<ScanEventsSyncWorker> logger,
    TimeProvider? timeProvider = null) : BackgroundService
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await queue.ReclaimExpiredLeasesAsync(stoppingToken);
                var options = remoteOptions.Value;
                var lease = await queue.LeaseScansAsync(identityOptions.Value.TerminalId, options.SyncBatchSize, options.LeaseDuration, stoppingToken);
                if (lease is null)
                {
                    await Task.Delay(options.SyncInterval, clock, stoppingToken);
                    continue;
                }

                var result = await client.UploadAsync(identityOptions.Value.TerminalId, lease.Events, stoppingToken);
                if (result.Succeeded && result.Response is not null)
                {
                    syncHealth.ReportCentral(true);
                    await queue.ApplyScanOutcomesAsync(lease.LeaseId, result.Response.Results, stoppingToken);
                }
                else if (result.Retryable)
                {
                    syncHealth.ReportCentral(false);
                    var delay = result.RetryAfter ?? GetBackoff(lease.Events);
                    await queue.ReturnScansToPendingAsync(lease.LeaseId, clock.GetUtcNow().Add(delay), result.FailureCode, stoppingToken);
                }
                else
                {
                    syncHealth.ReportCentral(false);
                    var outcomes = lease.Events.Select(item => new ScanEventSyncResult(item.Id, ScanEventSyncOutcome.Rejected, result.FailureCode ?? "central_rejected")).ToArray();
                    await queue.ApplyScanOutcomesAsync(lease.LeaseId, outcomes, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unexpected scan synchronization failure");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private static TimeSpan GetBackoff(IReadOnlyCollection<QueuedScanEvent> events)
    {
        var attempts = events.Count == 0 ? 1 : Math.Clamp(events.Max(item => item.AttemptCount), 1, 6);
        return TimeSpan.FromSeconds(Math.Pow(2, attempts));
    }
}
