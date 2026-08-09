using System.Globalization;
using System.Text.RegularExpressions;
using Attendance.Contracts.Reader;
using Attendance.Reader.Abstractions;
using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.LocalApi;
using Attendance.Reader.Worker.Persistence;
using Attendance.Reader.Worker.Synchronization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker.Scanning;

public interface IScanRecorder
{
    Task<ScanRecordResult> RecordObservationAsync(CardObservation observation, CancellationToken cancellationToken = default);

    Task<ManualRecordResult> RecordManualAsync(
        Guid employeeId,
        string action,
        DateTimeOffset occurredAt,
        string reason,
        CancellationToken cancellationToken = default);
}

public sealed record ScanRecordResult(
    Guid EventId,
    long? TerminalSequence,
    bool IsStoredLocally,
    bool IsDuplicate,
    string? FailureCode = null);

public sealed record ManualRecordResult(
    Guid ManualEntryId,
    bool IsStoredLocally,
    bool IsDuplicate,
    string? FailureCode = null);

public sealed class ScanRecorder(
    IDbContextFactory<ReaderDbContext> dbContextFactory,
    IOptions<ReaderIdentityOptions> identityOptions,
    IOptions<CardReaderOptions> cardReaderOptions,
    ILocalCardEventPublisher eventPublisher,
    ILogger<ScanRecorder> logger,
    ReaderRosterRepository? rosterRepository = null,
    TimeProvider? timeProvider = null) : IScanRecorder
{
    private static readonly Regex UnsafeIdentifier = new("[^A-Z0-9:_./\\-]", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly SemaphoreSlim writeGate = new(1, 1);
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private readonly DuplicateObservationPolicy duplicatePolicy = new(
        timeProvider ?? TimeProvider.System,
        cardReaderOptions.Value.DuplicateObservationWindow);

    public async Task<ScanRecordResult> RecordObservationAsync(
        CardObservation observation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(observation);
        var cardIdentifier = NormalizeCardIdentifier(observation.CardIdentifier);
        if (cardIdentifier is null)
        {
            return new(Guid.Empty, null, false, false, "invalid_card_identifier");
        }

        if (identityOptions.Value.TerminalId == Guid.Empty || identityOptions.Value.SiteId == Guid.Empty)
        {
            return new(Guid.Empty, null, false, false, "terminal_not_configured");
        }

        if (duplicatePolicy.IsDuplicate(observation))
        {
            return new(Guid.Empty, null, false, true, "duplicate_observation");
        }

        var eventId = Guid.NewGuid();
        long terminalSequence;
        try
        {
            await writeGate.WaitAsync(cancellationToken);
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

                var terminalId = identityOptions.Value.TerminalId;
                var sequenceState = await dbContext.TerminalSequenceStates
                    .SingleOrDefaultAsync(state => state.TerminalId == terminalId, cancellationToken);
                if (sequenceState is null)
                {
                    sequenceState = new TerminalSequenceState { TerminalId = terminalId, NextSequence = 1 };
                    dbContext.TerminalSequenceStates.Add(sequenceState);
                }

                terminalSequence = sequenceState.NextSequence;
                if (terminalSequence <= 0 || terminalSequence == long.MaxValue)
                {
                    throw new InvalidOperationException("Terminal sequence state is exhausted or invalid.");
                }

                sequenceState.NextSequence = checked(terminalSequence + 1);
                var occurredAt = observation.ObservedAt;
                var queuedEvent = new QueuedScanEvent
                {
                    Id = eventId,
                    SiteId = identityOptions.Value.SiteId,
                    TerminalId = terminalId,
                    TerminalSequence = terminalSequence,
                    CardIdentifier = cardIdentifier,
                    EventType = "CardPresented",
                    OccurredAt = occurredAt,
                    DeviceUtcOffsetMinutes = checked((short)occurredAt.Offset.TotalMinutes),
                    ReaderName = observation.ReaderName.Trim(),
                    CardTechnology = observation.Technology.ToString(),
                    SyncStatus = QueuedScanStatus.Pending,
                    NextAttemptAtUtc = clock.GetUtcNow()
                };
                dbContext.QueuedScanEvents.Add(queuedEvent);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                duplicatePolicy.Record(observation);
            }
            finally
            {
                writeGate.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to durably record a card observation");
            return new(eventId, null, false, false, "local_storage_failure");
        }

        Persistence.CachedCardAssignment? assignment = null;
        if (rosterRepository is not null)
        {
            try
            {
                assignment = await rosterRepository.FindByCardAsync(cardIdentifier, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Stored card event {EventId} could not resolve a local roster assignment", eventId);
            }
        }
        var maskedIdentifier = MaskCardIdentifier(cardIdentifier);
        var message = new CardPresentedMessage(
            1,
            eventId,
            identityOptions.Value.TerminalId,
            maskedIdentifier,
            observation.ObservedAt,
            true,
            "queued",
            assignment?.DisplayName,
            assignment is not null);
        try
        {
            await eventPublisher.PublishAsync(message, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Publication is intentionally best effort: the durable event remains queued.
            logger.LogWarning(exception, "Card event {EventId} was stored but local publication failed", eventId);
        }

        return new(eventId, terminalSequence, true, false);
    }

    public async Task<ManualRecordResult> RecordManualAsync(
        Guid employeeId,
        string action,
        DateTimeOffset occurredAt,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty)
        {
            return new(Guid.Empty, false, false, "invalid_employee_id");
        }

        if (identityOptions.Value.SiteId == Guid.Empty)
        {
            return new(Guid.Empty, false, false, "terminal_not_configured");
        }

        if (!action.Equals("CheckIn", StringComparison.OrdinalIgnoreCase) && !action.Equals("CheckOut", StringComparison.OrdinalIgnoreCase))
        {
            return new(Guid.Empty, false, false, "invalid_action");
        }

        reason = reason.Trim();
        if (reason.Length is < 1 or > 512)
        {
            return new(Guid.Empty, false, false, "invalid_reason");
        }

        var entryId = Guid.NewGuid();
        try
        {
            await writeGate.WaitAsync(cancellationToken);
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
                dbContext.QueuedManualAttendances.Add(new QueuedManualAttendance
                {
                    Id = entryId,
                    EmployeeId = employeeId,
                    SiteId = identityOptions.Value.SiteId,
                    Action = action.Equals("CheckIn", StringComparison.OrdinalIgnoreCase) ? "CheckIn" : "CheckOut",
                    OccurredAt = occurredAt,
                    Reason = reason,
                    Source = "Manual",
                    SyncStatus = ManualAttendanceSyncStatus.Pending,
                    NextAttemptAtUtc = clock.GetUtcNow()
                });
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                writeGate.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to durably record a manual attendance entry");
            return new(entryId, false, false, "local_storage_failure");
        }

        return new(entryId, true, false);
    }

    private static string? NormalizeCardIdentifier(string value)
    {
        var normalized = value.Trim().ToUpperInvariant();
        return normalized.Length is < 1 or > 128 || UnsafeIdentifier.IsMatch(normalized)
            ? null
            : normalized;
    }

    private static string MaskCardIdentifier(string identifier)
    {
        if (identifier.Length <= 4)
        {
            return new string('*', identifier.Length);
        }

        return new string('*', identifier.Length - 4) + identifier[^4..];
    }
}
