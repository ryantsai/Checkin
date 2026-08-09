namespace Attendance.Kiosk.Services;

public sealed class KioskSession(
    IReaderServiceClient reader,
    KioskRuntimeOptions options,
    IKioskLocalizer? localizer = null) : IAsyncDisposable
{
    private readonly SemaphoreSlim startGate = new(1, 1);
    private readonly HashSet<Guid> seenEventIds = [];
    private CancellationTokenSource? monitorCancellation;
    private Task? monitorTask;
    private Task? eventTask;
    private CancellationTokenSource? feedbackCancellation;
    private bool started;

    public event Action? StateChanged;

    public KioskConnectionState ConnectionState { get; private set; } = KioskConnectionState.Starting;

    public ReaderStatusSnapshot Status { get; private set; } = new(
        false,
        "starting",
        false,
        "unknown",
        false,
        "unknown",
        null,
        "unknown",
        false,
        "unknown",
        0,
        null,
        null,
        0,
        DateTimeOffset.UtcNow);

    public KioskFeedbackState FeedbackState { get; private set; } = KioskFeedbackState.Ready;

    public KioskRecordResult? LastResult { get; private set; }

    public IReadOnlyList<KioskEmployee> Employees { get; private set; } = [];

    public bool RosterLoaded { get; private set; }

    public string? RosterError { get; private set; }

    public bool IsTestMode => reader.IsTestMode;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await startGate.WaitAsync(cancellationToken);
        try
        {
            if (started)
            {
                return;
            }

            started = true;
            monitorCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            SetConnectionState(KioskConnectionState.Discovering);
            await RefreshAsync(monitorCancellation.Token);
            await SearchRosterAsync(string.Empty, monitorCancellation.Token);
            monitorTask = MonitorAsync(monitorCancellation.Token);
            eventTask = ListenForCardEventsAsync(monitorCancellation.Token);
        }
        finally
        {
            startGate.Release();
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        SetConnectionState(KioskConnectionState.Discovering);
        try
        {
            var snapshot = await reader.GetStatusAsync(cancellationToken);
            Status = snapshot;
            if (snapshot.ProtocolVersion > options.SupportedProtocolVersion)
            {
                SetConnectionState(KioskConnectionState.UpgradeRequired);
            }
            else if (!snapshot.ServiceReachable)
            {
                SetConnectionState(KioskConnectionState.ServiceUnavailable);
            }
            else if (!snapshot.StorageReady)
            {
                SetConnectionState(KioskConnectionState.StorageUnavailable);
            }
            else if (!snapshot.ReaderConnected)
            {
                SetConnectionState(KioskConnectionState.ReaderUnavailable);
            }
            else if (snapshot.ServiceState.Equals("pairing", StringComparison.OrdinalIgnoreCase))
            {
                SetConnectionState(KioskConnectionState.Pairing);
            }
            else if (snapshot.CentralOnline == false || !snapshot.RosterReady)
            {
                SetConnectionState(KioskConnectionState.Degraded);
            }
            else
            {
                SetConnectionState(KioskConnectionState.Ready);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ReaderServiceException)
        {
            Status = Status with
            {
                ServiceReachable = false,
                ServiceState = "unavailable",
                CheckedAtUtc = DateTimeOffset.UtcNow
            };
            SetConnectionState(KioskConnectionState.ServiceUnavailable);
        }
        catch (HttpRequestException)
        {
            Status = Status with
            {
                ServiceReachable = false,
                ServiceState = "unavailable",
                CheckedAtUtc = DateTimeOffset.UtcNow
            };
            SetConnectionState(KioskConnectionState.ServiceUnavailable);
        }
    }

    public async Task SearchRosterAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        if (!Status.ServiceReachable && !reader.IsTestMode)
        {
            Employees = [];
            RosterLoaded = false;
            RosterError = Text("service_unavailable", "Reader service is unavailable.");
            NotifyChanged();
            return;
        }

        try
        {
            var employees = await reader.SearchRosterAsync(search, 24, cancellationToken);
            Employees = employees;
            RosterLoaded = true;
            RosterError = null;
            NotifyChanged();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ReaderServiceException)
        {
            RosterLoaded = false;
            RosterError = Text("roster_unavailable", "Roster is not available on this kiosk.");
            NotifyChanged();
        }
        catch (HttpRequestException)
        {
            RosterLoaded = false;
            RosterError = Text("roster_unavailable", "Roster is not available on this kiosk.");
            NotifyChanged();
        }
    }

    public async Task TriggerRosterSyncAsync(CancellationToken cancellationToken = default)
    {
        RosterError = null;
        NotifyChanged();
        try
        {
            await reader.TriggerRosterSyncAsync(cancellationToken);
            await SearchRosterAsync(string.Empty, cancellationToken);
            await RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ReaderServiceException)
        {
            RosterError = Text("roster_sync_failed", "Roster sync could not be started.");
            NotifyChanged();
        }
        catch (HttpRequestException)
        {
            RosterError = Text("roster_sync_failed", "Roster sync could not be started.");
            NotifyChanged();
        }
    }

    public async Task RecordManualAsync(
        KioskEmployee employee,
        KioskAttendanceAction action,
        CancellationToken cancellationToken = default)
    {
        if ((!Status.ServiceReachable || !Status.StorageReady) && !reader.IsTestMode)
        {
            SetFailed(Text("reader_service_unavailable", "Scanning is unavailable. Retry when the reader service is ready."));
            return;
        }

        SetProcessing();
        try
        {
            var result = await reader.RecordManualAttendanceAsync(employee, action, cancellationToken);
            AcceptResult(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ReaderServiceException)
        {
            SetFailed(Text("manual_save_failed", "The reader service could not save this entry."));
        }
        catch (HttpRequestException)
        {
            SetFailed(Text("manual_save_failed", "The reader service could not save this entry."));
        }
    }

    public async Task SimulateCardAsync(CancellationToken cancellationToken = default)
    {
        if (!reader.IsTestMode)
        {
            return;
        }

        SetProcessing();
        try
        {
            AcceptResult(await reader.SimulateCardAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            SetFailed(Text("test_scan_failed", "The test scan could not be recorded."));
        }
    }

    public void ApplyCardEvent(KioskCardEvent cardEvent)
    {
        if (cardEvent.EventId != Guid.Empty && !seenEventIds.Add(cardEvent.EventId))
        {
            return;
        }

        var name = cardEvent.DisplayName;
        if (string.IsNullOrWhiteSpace(name))
        {
            name = Employees.FirstOrDefault(employee =>
                string.Equals(employee.CardIdentifier, cardEvent.CardIdentifier, StringComparison.OrdinalIgnoreCase))?.DisplayName;
        }

        if (!cardEvent.IsStoredLocally)
        {
            LastResult = new KioskRecordResult(
                cardEvent.EventId,
                KioskFeedbackState.Failed,
                name,
                cardEvent.OccurredAt,
                false,
                false,
                cardEvent.ReasonCode,
                Text("scan_save_failed", "This scan could not be saved on the kiosk."));
        }
        else if (cardEvent.IsKnownCard == false || string.IsNullOrWhiteSpace(name))
        {
            LastResult = new KioskRecordResult(
                cardEvent.EventId,
                KioskFeedbackState.Unknown,
                null,
                cardEvent.OccurredAt,
                cardEvent.IsStoredLocally,
                false,
                cardEvent.ReasonCode,
                Text("unknown_card_help", "This card is not recognized. Please ask an operator for help."));
        }
        else
        {
            var synchronized = cardEvent.IsSynchronized == true;
            LastResult = new KioskRecordResult(
                cardEvent.EventId,
                synchronized ? KioskFeedbackState.Synchronized : KioskFeedbackState.WaitingForNetwork,
                name,
                cardEvent.OccurredAt,
                true,
                synchronized,
                cardEvent.ReasonCode,
                synchronized
                    ? Text("attendance_synchronized", "Attendance synchronized.")
                    : Text("saved_waiting_network", "Saved on this kiosk. Waiting for network."));
        }

        FeedbackState = LastResult.State;
        NotifyChanged();
        ScheduleReadyReset();
    }

    private async Task MonitorAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(options.StatusRefreshInterval);
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            await RefreshAsync(cancellationToken);
        }
    }

    private async Task ListenForCardEventsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await reader.ListenForCardEventsAsync(
                cardEvent =>
                {
                    ApplyCardEvent(cardEvent);
                    return Task.CompletedTask;
                },
                async () =>
                {
                    await RefreshAsync(cancellationToken);
                    await SearchRosterAsync(string.Empty, cancellationToken);
                },
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            SetConnectionState(KioskConnectionState.Disconnected);
        }
    }

    private void AcceptResult(KioskRecordResult result)
    {
        var message = result.State switch
        {
            KioskFeedbackState.Synchronized => Text("attendance_synchronized", "Attendance synchronized."),
            KioskFeedbackState.WaitingForNetwork => Text("saved_waiting_network", "Saved on this kiosk. Waiting for network."),
            KioskFeedbackState.Unknown => Text("unknown_card_help", "This card is not recognized. Please ask an operator for help."),
            KioskFeedbackState.Failed or KioskFeedbackState.Rejected => Text("attendance_not_recorded", "Attendance not recorded."),
            KioskFeedbackState.Conflict => Text("ask_for_help", "Please ask for help."),
            _ => result.Message
        };
        LastResult = result with { Message = message };
        FeedbackState = result.State;
        NotifyChanged();
        ScheduleReadyReset();
    }

    private void SetProcessing()
    {
        feedbackCancellation?.Cancel();
        FeedbackState = KioskFeedbackState.Processing;
        LastResult = null;
        NotifyChanged();
    }

    private void SetFailed(string message)
    {
        LastResult = new KioskRecordResult(
            Guid.Empty,
            KioskFeedbackState.Failed,
            null,
            DateTimeOffset.UtcNow,
            false,
            false,
            null,
            message);
        FeedbackState = KioskFeedbackState.Failed;
        NotifyChanged();
    }

    private void ScheduleReadyReset()
    {
        feedbackCancellation?.Cancel();
        feedbackCancellation?.Dispose();
        feedbackCancellation = new CancellationTokenSource();
        var token = feedbackCancellation.Token;
        _ = ResetFeedbackAsync(token);
    }

    private async Task ResetFeedbackAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(7), cancellationToken);
            FeedbackState = KioskFeedbackState.Ready;
            LastResult = null;
            NotifyChanged();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private void SetConnectionState(KioskConnectionState state)
    {
        if (ConnectionState == state)
        {
            NotifyChanged();
            return;
        }

        ConnectionState = state;
        NotifyChanged();
    }

    private void NotifyChanged() => StateChanged?.Invoke();

    private string Text(string key, string fallback) => localizer?[key] ?? fallback;

    public async ValueTask DisposeAsync()
    {
        feedbackCancellation?.Cancel();
        feedbackCancellation?.Dispose();
        monitorCancellation?.Cancel();
        if (monitorTask is not null)
        {
            try
            {
                await monitorTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        if (eventTask is not null)
        {
            try
            {
                await eventTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        monitorCancellation?.Dispose();
        startGate.Dispose();
    }
}
