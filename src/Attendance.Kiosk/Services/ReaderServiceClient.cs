using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Attendance.Contracts.Synchronization;
using Microsoft.AspNetCore.SignalR.Client;

namespace Attendance.Kiosk.Services;

public sealed class ReaderServiceClient(HttpClient httpClient, KioskRuntimeOptions? runtimeOptions = null) : IReaderServiceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public bool IsTestMode => false;

    private string? PairingToken => runtimeOptions?.PairingToken;

    public async Task<ReaderStatusSnapshot> GetStatusAsync(
        CancellationToken cancellationToken = default)
    {
        using var document = await GetDocumentAsync("api/v1/reader/status", cancellationToken);
        var root = document.RootElement;
        var serviceState = ReadString(root, "serviceState", "state", "status") ?? "unknown";
        var serviceReady = IsPositive(serviceState)
            || ReadBool(root, "serviceReady", "readyToRecord", "ready", "healthy") == true;
        if (serviceState.Equals("unknown", StringComparison.OrdinalIgnoreCase)
            && ReadBool(root, "readyToRecord") is bool readyToRecord)
        {
            serviceState = readyToRecord ? "ready" : "degraded";
        }

        var reader = Find(root, "reader", "readerStatus");
        var readerState = ReadString(reader, "state", "status")
            ?? ReadString(root, "readerState")
            ?? (ReadBool(reader, "connected", "ready") == true ? "connected" : "unknown");
        var readerConnected = ReadBool(root, "readerConnected", "readerReady")
            ?? ReadBool(reader, "connected", "ready")
            ?? (IsPositive(readerState) || serviceReady);

        var storage = Find(root, "storage", "database");
        var storageState = ReadString(storage, "state", "status")
            ?? ReadString(root, "storageState", "databaseState")
            ?? (ReadBool(storage, "ready", "writable", "available") == true ? "ready" : "unknown");
        var storageReady = ReadBool(root, "storageReady", "storageWritable", "databaseReady")
            ?? ReadBool(storage, "ready", "writable", "available")
            ?? serviceReady;

        var central = Find(root, "central", "centralStatus", "network");
        var centralState = ReadString(central, "state", "status")
            ?? ReadString(root, "centralState", "syncState")
            ?? "unknown";
        var centralOnline = ReadBool(root, "centralOnline", "centralConnected")
            ?? ReadBool(central, "online", "connected", "available")
            ?? IsPositive(centralState);

        var roster = Find(root, "roster", "rosterStatus");
        var rosterState = ReadString(roster, "state", "status")
            ?? ReadString(root, "rosterState")
            ?? "unknown";
        var rosterReady = ReadBool(root, "rosterReady", "rosterAvailable")
            ?? ReadBool(roster, "ready", "available")
            ?? IsPositive(rosterState);

        var queue = Find(root, "queue", "pendingQueue");
        var pendingCount = ReadInt(root, "pendingCount", "queuePending", "pending")
            ?? ReadInt(queue, "count", "pending", "pendingCount")
            ?? 0;
        var oldestPending = ReadDateTimeOffset(root, "oldestPendingAt", "queueOldestAt")
            ?? ReadDateTimeOffset(queue, "oldestAt", "oldestPendingAt");

        var protocolVersion = ReadInt(root, "protocolVersion", "schemaVersion") ?? 1;
        var rosterVersion = ReadString(root, "rosterVersion", "roster.version")
            ?? ReadString(roster, "version", "cursor");

        return new ReaderStatusSnapshot(
            serviceReady,
            serviceState,
            readerConnected,
            readerState,
            storageReady,
            storageState,
            centralOnline,
            centralState,
            rosterReady,
            rosterState,
            Math.Max(0, pendingCount),
            oldestPending,
            rosterVersion,
            protocolVersion,
            DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<KioskEmployee>> SearchRosterAsync(
        string? search,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var encodedSearch = Uri.EscapeDataString(search?.Trim() ?? string.Empty);
        var boundedLimit = Math.Clamp(limit, 1, 100);
        JsonDocument document;
        try
        {
            document = await GetDocumentAsync(
                $"api/v1/reader/roster?search={encodedSearch}&limit={boundedLimit}",
                cancellationToken);
        }
        catch (ReaderServiceException)
        {
            document = await GetDocumentAsync(
                $"api/v1/reader/roster/search?query={encodedSearch}&limit={boundedLimit}",
                cancellationToken);
        }

        using (document)
        {
            var entries = EnumerateItems(document.RootElement);
            return entries
                .Select(ParseEmployee)
                .Where(employee => employee is not null && employee.IsActive)
                .Cast<KioskEmployee>()
                .Take(boundedLimit)
                .ToArray();
        }
    }

    public async Task TriggerRosterSyncAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/reader/roster/sync");
        AddPairingHeader(request);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.Accepted)
        {
            throw await CreateExceptionAsync(response, "Roster synchronization could not be started.");
        }
    }

    public async Task<KioskRecordResult> RecordManualAttendanceAsync(
        KioskEmployee employee,
        KioskAttendanceAction action,
        CancellationToken cancellationToken = default)
    {
        var manualEntryId = Guid.NewGuid();
        var occurredAt = DateTimeOffset.UtcNow;
        var request = new ManualAttendanceEntryRequest(
            manualEntryId,
            employee.EmployeeId,
            Guid.Empty,
            action.ToString(),
            occurredAt,
            "Kiosk manual attendance entry");

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "api/v1/reader/manual-attendance")
        {
            Content = JsonContent.Create(request, options: JsonOptions)
        };
        AddPairingHeader(requestMessage);
        using var response = await httpClient.SendAsync(requestMessage, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync(response, "Manual attendance could not be recorded.");
        }

        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
        var root = document.RootElement;
        var localStored = ReadBool(
                root,
                "locallyStored",
                "isStoredLocally",
                "storedLocally",
                "accepted")
            ?? true;
        var accepted = ReadBool(root, "accepted", "success", "ok") ?? localStored;
        var duplicate = ReadBool(root, "duplicate", "isDuplicate") == true;
        var synchronized = ReadBool(root, "synchronized", "isSynchronized", "centralSynchronized")
            ?? IsPositive(ReadString(root, "centralSyncState", "syncState", "connectivityStatus"));
        var reasonCode = ReadString(root, "reasonCode", "reason", "message");
        var eventId = ReadGuid(root, "eventId", "manualEntryId", "entryId") ?? manualEntryId;
        var recordedAt = ReadDateTimeOffset(root, "recordedAtUtc", "occurredAt", "recordedAt") ?? occurredAt;
        var state = !accepted || !localStored
            ? KioskFeedbackState.Failed
            : duplicate
                ? KioskFeedbackState.Synchronized
                : synchronized
                    ? KioskFeedbackState.Synchronized
                    : KioskFeedbackState.WaitingForNetwork;
        var message = state switch
        {
            KioskFeedbackState.Synchronized => "Attendance synchronized.",
            KioskFeedbackState.WaitingForNetwork => "Saved on this kiosk. Waiting for network.",
            _ => reasonCode ?? "Attendance could not be recorded."
        };

        return new KioskRecordResult(
            eventId,
            state,
            employee.DisplayName,
            recordedAt,
            localStored,
            synchronized,
            reasonCode,
            message);
    }

    public Task<KioskRecordResult> SimulateCardAsync(CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Card simulation is available only in test mode.");
    }

    public async Task ListenForCardEventsAsync(
        Func<KioskCardEvent, Task> onCardEvent,
        Func<Task>? onReconnected = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(onCardEvent);
        var hubUri = new Uri(httpClient.BaseAddress ?? new Uri("http://127.0.0.1:47621/"), "hubs/card-events");
        await using var connection = new HubConnectionBuilder()
            .WithUrl(hubUri, connectionOptions =>
            {
                if (!string.IsNullOrWhiteSpace(PairingToken))
                {
                    connectionOptions.Headers["X-Reader-Pairing-Token"] = PairingToken;
                }
            })
            .WithAutomaticReconnect()
            .Build();
        connection.On<JsonElement>("cardPresented", async payload =>
        {
            var cardEvent = ParseCardEvent(payload);
            await onCardEvent(cardEvent);
        });
        if (onReconnected is not null)
        {
            connection.Reconnected += async _ =>
            {
                await onReconnected();
            };
        }

        await connection.StartAsync(cancellationToken);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        finally
        {
            await connection.StopAsync();
        }
    }

    private async Task<JsonDocument> GetDocumentAsync(
        string path,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        AddPairingHeader(request);
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateExceptionAsync(response, "Reader service did not return a usable response.");
        }

        return await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
    }

    private void AddPairingHeader(HttpRequestMessage request)
    {
        if (!string.IsNullOrWhiteSpace(PairingToken))
        {
            request.Headers.TryAddWithoutValidation("X-Reader-Pairing-Token", PairingToken);
        }
    }

    private static async Task<ReaderServiceException> CreateExceptionAsync(
        HttpResponseMessage response,
        string fallback)
    {
        var detail = string.Empty;
        try
        {
            detail = await response.Content.ReadAsStringAsync();
        }
        catch (HttpRequestException)
        {
        }

        var suffix = string.IsNullOrWhiteSpace(detail)
            ? response.StatusCode.ToString()
            : $"{response.StatusCode}: {detail[..Math.Min(detail.Length, 160)]}";
        return new ReaderServiceException($"{fallback} ({suffix})");
    }

    private static IEnumerable<JsonElement> EnumerateItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.EnumerateArray();
        }

        foreach (var propertyName in new[] { "assignments", "employees", "items", "entries", "results", "data" })
        {
            var value = Find(root, propertyName);
            if (value.ValueKind == JsonValueKind.Array)
            {
                return value.EnumerateArray();
            }
        }

        return [];
    }

    private static KioskEmployee? ParseEmployee(JsonElement value)
    {
        var employeeId = ReadGuid(value, "employeeId", "id") ?? Guid.Empty;
        var cardIdentifier = MaskCardIdentifier(ReadString(value, "maskedCardIdentifier", "cardIdentifier", "cardId", "cardUid") ?? string.Empty);
        var displayName = ReadString(value, "displayName", "name", "preferredName") ?? string.Empty;
        if (employeeId == Guid.Empty || cardIdentifier.Length == 0 || displayName.Length == 0)
        {
            return null;
        }

        return new KioskEmployee(
            employeeId,
            displayName,
            cardIdentifier,
            ReadBool(value, "isActive", "active") ?? true,
            ReadString(value, "department", "team"));
    }

    private static KioskCardEvent ParseCardEvent(JsonElement value)
    {
        var occurredAt = ReadDateTimeOffset(value, "occurredAt", "occurredAtUtc", "timestamp")
            ?? DateTimeOffset.UtcNow;
        var isStored = ReadBool(value, "isStoredLocally", "locallyStored", "storedLocally") ?? false;
        var synchronized = ReadBool(value, "isSynchronized", "synchronized", "centralSynchronized");
        if (synchronized is null)
        {
            synchronized = IsPositive(ReadString(value, "connectivityStatus", "centralSyncState", "syncState"));
        }

        return new KioskCardEvent(
            ReadGuid(value, "eventId", "id") ?? Guid.Empty,
            MaskCardIdentifier(ReadString(value, "maskedCardIdentifier", "cardIdentifier", "cardId", "cardUid") ?? string.Empty),
            ReadString(value, "displayName", "name", "preferredName"),
            occurredAt,
            isStored,
            synchronized,
            ReadString(value, "reasonCode", "reason", "failureCode"),
            ReadBool(value, "isKnownCard", "isKnown", "known"));
    }

    private static JsonElement Find(JsonElement element, params string[] paths)
    {
        foreach (var path in paths)
        {
            var current = element;
            var found = true;
            foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                if (current.ValueKind != JsonValueKind.Object)
                {
                    found = false;
                    break;
                }

                var property = current.EnumerateObject()
                    .FirstOrDefault(property => string.Equals(property.Name, segment, StringComparison.OrdinalIgnoreCase));
                if (property.Equals(default(JsonProperty)))
                {
                    found = false;
                    break;
                }

                current = property.Value;
            }

            if (found)
            {
                return current;
            }
        }

        return default;
    }

    private static string? ReadString(JsonElement element, params string[] paths)
    {
        var value = Find(element, paths);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.ToString(),
            _ => null
        };
    }

    private static bool? ReadBool(JsonElement element, params string[] paths)
    {
        var value = Find(element, paths);
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number != 0;
        }

        if (value.ValueKind == JsonValueKind.String
            && bool.TryParse(value.GetString(), out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static int? ReadInt(JsonElement element, params string[] paths)
    {
        var value = Find(element, paths);
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
            ? number
            : null;
    }

    private static Guid? ReadGuid(JsonElement element, params string[] paths)
    {
        var value = ReadString(element, paths);
        return Guid.TryParse(value, out var guid) ? guid : null;
    }

    private static DateTimeOffset? ReadDateTimeOffset(JsonElement element, params string[] paths)
    {
        var value = ReadString(element, paths);
        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : null;
    }

    private static bool IsPositive(string? state)
    {
        return state is not null
            && (state.Equals("ready", StringComparison.OrdinalIgnoreCase)
                || state.Equals("connected", StringComparison.OrdinalIgnoreCase)
                || state.Equals("online", StringComparison.OrdinalIgnoreCase)
                || state.Equals("ok", StringComparison.OrdinalIgnoreCase)
                || state.Equals("healthy", StringComparison.OrdinalIgnoreCase)
                || state.Equals("synchronized", StringComparison.OrdinalIgnoreCase));
    }

    private static string MaskCardIdentifier(string identifier)
    {
        if (identifier.Length == 0 || identifier.Contains('*', StringComparison.Ordinal))
        {
            return identifier;
        }

        return identifier.Length <= 4
            ? new string('*', identifier.Length)
            : new string('*', identifier.Length - 4) + identifier[^4..];
    }
}

public sealed class TestReaderServiceClient : IReaderServiceClient
{
    private readonly IReadOnlyList<KioskEmployee> employees =
    [
        new(Guid.Parse("5a4b8d29-8ce9-4fc9-bf6c-0dbe3d22a001"), "Alex Morgan", "TEST-0001", true, "Operations"),
        new(Guid.Parse("5a4b8d29-8ce9-4fc9-bf6c-0dbe3d22a002"), "Jamie Lee", "TEST-0002", true, "Design"),
        new(Guid.Parse("5a4b8d29-8ce9-4fc9-bf6c-0dbe3d22a003"), "Riley Chen", "TEST-0003", true, "Engineering"),
        new(Guid.Parse("5a4b8d29-8ce9-4fc9-bf6c-0dbe3d22a004"), "Sam Patel", "TEST-0004", true, "Support")
    ];

    private int simulationIndex;

    public bool IsTestMode => true;

    public Task<ReaderStatusSnapshot> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new ReaderStatusSnapshot(
            true,
            "ready",
            true,
            "connected",
            true,
            "ready",
            true,
            "online",
            true,
            "fresh",
            0,
            null,
            "test-roster",
            1,
            DateTimeOffset.UtcNow));
    }

    public Task<IReadOnlyList<KioskEmployee>> SearchRosterAsync(
        string? search,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var query = search?.Trim() ?? string.Empty;
        var result = employees
            .Where(employee => query.Length == 0
                || employee.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || employee.Department?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
            .Take(Math.Clamp(limit, 1, 100))
            .ToArray();
        return Task.FromResult<IReadOnlyList<KioskEmployee>>(result);
    }

    public Task TriggerRosterSyncAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<KioskRecordResult> RecordManualAttendanceAsync(
        KioskEmployee employee,
        KioskAttendanceAction action,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(CreateResult(employee));
    }

    public Task<KioskRecordResult> SimulateCardAsync(CancellationToken cancellationToken = default)
    {
        var employee = employees[simulationIndex++ % employees.Count];
        return Task.FromResult(CreateResult(employee));
    }

    public Task ListenForCardEventsAsync(
        Func<KioskCardEvent, Task> onCardEvent,
        Func<Task>? onReconnected = null,
        CancellationToken cancellationToken = default) => Task.CompletedTask;

    private static KioskRecordResult CreateResult(KioskEmployee employee)
    {
        return new KioskRecordResult(
            Guid.NewGuid(),
            KioskFeedbackState.Synchronized,
            employee.DisplayName,
            DateTimeOffset.UtcNow,
            true,
            true,
            null,
            "Test scan synchronized.");
    }
}
