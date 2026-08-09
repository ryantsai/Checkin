using Attendance.Application.ScanEvents;
using Attendance.Application.Attendance;
using Attendance.Contracts.Synchronization;
using Attendance.Domain.Cards;
using Attendance.Domain.Attendance;
using Attendance.Domain.ScanEvents;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlScanEventIngestor(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider,
    ScanIngestionOptions options,
    IAttendanceDerivationService? derivationService,
    ILogger<SqlScanEventIngestor> logger) : IScanEventIngestor
{
    public async Task<SyncScanEventsResponse> IngestAsync(
        SyncScanEventsRequest request,
        CancellationToken cancellationToken)
    {
        ValidateRequestShape(request);

        var results = new List<ScanEventSyncResult>(request.Events.Count);
        var accepted = new List<RawScanEvent>();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        // The production provider is transactional; keeping the in-memory provider usable
        // makes the ingestion use case independently testable without weakening the
        // relational transaction boundary.
        await using var transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var terminal = await dbContext.Terminals
            .SingleOrDefaultAsync(x => x.Id == request.TerminalId, cancellationToken);
        if (terminal is null || !terminal.IsActive)
        {
            return new SyncScanEventsResponse(options.SupportedSchemaVersion, request.Events.Select(x => Rejected(x.EventId, "terminal_not_found")).ToArray(), null);
        }

        var seenEventIds = new HashSet<Guid>();
        var seenSequences = new HashSet<long>();
        foreach (var dto in request.Events)
        {
            var result = await ProcessEventAsync(
                dbContext,
                request,
                dto,
                terminal,
                seenEventIds,
                seenSequences,
                accepted,
                cancellationToken);
            results.Add(result);
        }

        if (accepted.Count > 0)
        {
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }
            }
            catch (DbUpdateException)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }
                return await RecheckAfterConcurrentWriteAsync(request, cancellationToken);
            }
        }
        else
        {
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }

        if (derivationService is not null)
        {
            foreach (var scan in accepted)
            {
                try
                {
                    await derivationService.DeriveFromScanAsync(scan, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "Attendance derivation failed for event {EventId}.", scan.Id);
                }
            }
        }

        return new SyncScanEventsResponse(options.SupportedSchemaVersion, results, null);
    }

    private async Task<ScanEventSyncResult> ProcessEventAsync(
        AttendanceDbContext dbContext,
        SyncScanEventsRequest request,
        ScanEventDto dto,
        Attendance.Domain.Terminals.Terminal terminal,
        HashSet<Guid> seenEventIds,
        HashSet<long> seenSequences,
        ICollection<RawScanEvent> accepted,
        CancellationToken cancellationToken)
    {
        if (dto.TerminalId != request.TerminalId)
        {
            return Rejected(dto.EventId, "terminal_mismatch");
        }

        if (dto.SiteId != terminal.SiteId)
        {
            return Rejected(dto.EventId, "site_mismatch");
        }

        if (!seenEventIds.Add(dto.EventId) || !seenSequences.Add(dto.TerminalSequence))
        {
            return Rejected(dto.EventId, "duplicate_in_request");
        }

        if (dto.EventId == Guid.Empty || dto.TerminalSequence <= 0)
        {
            return Rejected(dto.EventId, "invalid_identifier");
        }

        if (!Enum.TryParse<ScanEventType>(dto.EventType, true, out var eventType))
        {
            return Rejected(dto.EventId, "unsupported_event_type");
        }

        if (dto.DeviceUtcOffsetMinutes != dto.OccurredAt.Offset.TotalMinutes)
        {
            return Rejected(dto.EventId, "offset_mismatch");
        }

        var now = timeProvider.GetUtcNow();
        var occurredUtc = dto.OccurredAt.ToUniversalTime();
        if (occurredUtc < now - options.MaximumClockSkew || occurredUtc > now + options.MaximumClockSkew)
        {
            return Rejected(dto.EventId, "timestamp_out_of_bounds");
        }

        string normalizedCard;
        try
        {
            normalizedCard = CardIdentifier.Normalize(dto.CardIdentifier);
        }
        catch (ArgumentException)
        {
            return Rejected(dto.EventId, "invalid_card_identifier");
        }

        var existingById = await dbContext.RawScanEvents
            .SingleOrDefaultAsync(x => x.Id == dto.EventId, cancellationToken);
        var existingBySequence = await dbContext.RawScanEvents
            .SingleOrDefaultAsync(
                x => x.TerminalId == request.TerminalId && x.TerminalSequence == dto.TerminalSequence,
                cancellationToken);

        if (existingById is not null || existingBySequence is not null)
        {
            var existing = existingById ?? existingBySequence!;
            return IsCanonicalMatch(existing, dto, normalizedCard, eventType)
                ? new ScanEventSyncResult(dto.EventId, ScanEventSyncOutcome.Duplicate, null)
                : new ScanEventSyncResult(dto.EventId, ScanEventSyncOutcome.Conflict, "idempotency_conflict");
        }

        RawScanEvent scan;
        try
        {
            scan = RawScanEvent.Receive(
                dto.EventId,
                dto.SiteId,
                dto.TerminalId,
                dto.TerminalSequence,
                normalizedCard,
                eventType,
                dto.OccurredAt,
                now);
        }
        catch (ArgumentException)
        {
            return Rejected(dto.EventId, "invalid_event");
        }

        dbContext.RawScanEvents.Add(scan);
        dbContext.AttendanceProjectionWorkItems.Add(AttendanceProjectionWorkItem.Queue(scan.Id, now));
        terminal.MarkAcceptedSequence(dto.TerminalSequence, now);
        accepted.Add(scan);
        return new ScanEventSyncResult(dto.EventId, ScanEventSyncOutcome.Accepted, null);
    }

    private async Task<SyncScanEventsResponse> RecheckAfterConcurrentWriteAsync(
        SyncScanEventsRequest request,
        CancellationToken cancellationToken)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var results = new List<ScanEventSyncResult>(request.Events.Count);
        foreach (var dto in request.Events)
        {
            var eventById = await context.RawScanEvents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == dto.EventId, cancellationToken);
            var eventBySequence = await context.RawScanEvents.AsNoTracking().SingleOrDefaultAsync(
                x => x.TerminalId == request.TerminalId && x.TerminalSequence == dto.TerminalSequence,
                cancellationToken);
            var existing = eventById ?? eventBySequence;
            results.Add(existing is null
                ? Rejected(dto.EventId, "concurrent_write")
                : IsCanonicalMatch(existing, dto, SafeNormalize(dto.CardIdentifier), ParseEventType(dto.EventType))
                    ? new ScanEventSyncResult(dto.EventId, ScanEventSyncOutcome.Duplicate, null)
                    : new ScanEventSyncResult(dto.EventId, ScanEventSyncOutcome.Conflict, "idempotency_conflict"));
        }

        return new SyncScanEventsResponse(options.SupportedSchemaVersion, results, null);
    }

    private static bool IsCanonicalMatch(
        RawScanEvent existing,
        ScanEventDto dto,
        string normalizedCard,
        ScanEventType eventType) =>
        existing.Id == dto.EventId &&
        existing.SiteId == dto.SiteId &&
        existing.TerminalId == dto.TerminalId &&
        existing.TerminalSequence == dto.TerminalSequence &&
        existing.CardIdentifier == normalizedCard &&
        existing.EventType == eventType &&
        existing.OccurredAt == dto.OccurredAt &&
        existing.DeviceUtcOffsetMinutes == dto.DeviceUtcOffsetMinutes;

    private void ValidateRequestShape(SyncScanEventsRequest request)
    {
        if (request.SchemaVersion != options.SupportedSchemaVersion)
        {
            throw new ScanIngestionValidationException("unsupported_schema_version");
        }

        if (request.TerminalId == Guid.Empty)
        {
            throw new ScanIngestionValidationException("terminal_required");
        }

        if (request.Events is null || request.Events.Count == 0 || request.Events.Count > options.MaxBatchSize)
        {
            throw new ScanIngestionValidationException("invalid_batch_size");
        }
    }

    private static ScanEventSyncResult Rejected(Guid eventId, string reasonCode) =>
        new(eventId, ScanEventSyncOutcome.Rejected, reasonCode);

    private static string SafeNormalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        try
        {
            return CardIdentifier.Normalize(value);
        }
        catch (ArgumentException)
        {
            return value.Trim().ToUpperInvariant();
        }
    }

    private static ScanEventType ParseEventType(string? value) =>
        Enum.TryParse<ScanEventType>(value, true, out var result) ? result : (ScanEventType)(-1);
}

public sealed class ScanIngestionValidationException(string reasonCode) : Exception(reasonCode)
{
    public string ReasonCode { get; } = reasonCode;
}
