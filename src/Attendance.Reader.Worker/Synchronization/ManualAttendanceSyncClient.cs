using System.Net;
using System.Net.Http.Json;
using Attendance.Contracts.Synchronization;
using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.Persistence;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.Synchronization;

public interface IManualAttendanceSyncClient
{
    Task<ManualSyncTransportResult> UploadAsync(QueuedManualAttendance entry, CancellationToken cancellationToken = default);
}

public sealed record ManualSyncTransportResult(
    bool Succeeded,
    bool Retryable,
    ManualAttendanceEntryResponse? Response,
    string? FailureCode,
    TimeSpan? RetryAfter = null);

public sealed class ManualAttendanceSyncClient(
    IHttpClientFactory httpClientFactory,
    IOptions<ReaderIdentityOptions> identityOptions,
    ILogger<ManualAttendanceSyncClient> logger) : IManualAttendanceSyncClient
{
    public async Task<ManualSyncTransportResult> UploadAsync(QueuedManualAttendance entry, CancellationToken cancellationToken = default)
    {
        var request = new ManualAttendanceEntryRequest(entry.Id, entry.EmployeeId, entry.SiteId, entry.Action, entry.OccurredAt, entry.Reason, entry.Source);
        try
        {
            using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "api/v1/manual-attendance-entries")
            {
                Content = JsonContent.Create(request)
            };
            if (!string.IsNullOrWhiteSpace(identityOptions.Value.Credential))
            {
                requestMessage.Headers.TryAddWithoutValidation("X-Terminal-Credential", identityOptions.Value.Credential);
            }
            requestMessage.Headers.TryAddWithoutValidation("X-Terminal-Id", identityOptions.Value.TerminalId.ToString());

            var client = httpClientFactory.CreateClient("central");
            using var response = await client.SendAsync(requestMessage, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var payload = await response.Content.ReadFromJsonAsync<ManualAttendanceEntryResponse>(cancellationToken: cancellationToken);
                return payload is null ? new(false, true, null, "empty_manual_response") : new(true, false, payload, null);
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
            logger.LogWarning(exception, "Central manual-attendance synchronization request failed");
            return new(false, true, null, "central_unreachable");
        }
    }
}

public sealed class ManualAttendanceSyncWorker(
    ReaderQueueRepository queue,
    IManualAttendanceSyncClient client,
    IOptions<ReaderRemoteServerOptions> remoteOptions,
    IOptions<ReaderIdentityOptions> identityOptions,
    ReaderSyncHealth syncHealth,
    ILogger<ManualAttendanceSyncWorker> logger,
    TimeProvider? timeProvider = null) : BackgroundService
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var options = remoteOptions.Value;
                var lease = await queue.LeaseManualEntriesAsync(identityOptions.Value.SiteId, options.SyncBatchSize, options.LeaseDuration, stoppingToken);
                if (lease is null)
                {
                    await Task.Delay(options.SyncInterval, clock, stoppingToken);
                    continue;
                }

                // Manual entries are sent one by one so each stable ID receives an explicit outcome.
                foreach (var entry in lease.Entries)
                {
                    var result = await client.UploadAsync(entry, stoppingToken);
                    if (result.Succeeded && result.Response is not null)
                    {
                        syncHealth.ReportCentral(true);
                        await queue.ApplyManualOutcomeAsync(lease.LeaseId, entry.Id, result.Response.Accepted, result.Response.Duplicate, result.Response.ReasonCode, null, stoppingToken);
                    }
                    else if (!result.Retryable)
                    {
                        syncHealth.ReportCentral(false);
                        await queue.ApplyManualOutcomeAsync(lease.LeaseId, entry.Id, false, false, result.FailureCode ?? "central_rejected", null, stoppingToken);
                    }
                }

                // Any entries not completed above (for example a cancellation-safe transport failure) are retried together.
                if (lease.Entries.Any(entry => entry.SyncStatus == ManualAttendanceSyncStatus.InFlight))
                {
                    await queue.ReturnManualToPendingAsync(lease.LeaseId, clock.GetUtcNow().Add(TimeSpan.FromSeconds(4)), "manual_sync_retry", stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unexpected manual-attendance synchronization failure");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
