using System.Security.Cryptography;
using System.Text;
using Attendance.Application.Terminals;
using Attendance.Domain.Auditing;
using Attendance.Domain.Terminals;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlTerminalCredentialValidator(IDbContextFactory<AttendanceDbContext> dbContextFactory)
    : ITerminalCredentialValidator
{
    public async Task<TerminalCredentialValidationResult> ValidateAsync(
        Guid terminalId,
        string presentedCredential,
        CancellationToken cancellationToken)
    {
        if (terminalId == Guid.Empty || string.IsNullOrWhiteSpace(presentedCredential))
        {
            return TerminalCredentialValidationResult.Invalid("invalid_terminal_credential");
        }

        var hash = ComputeHash(presentedCredential);
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var credential = await dbContext.TerminalCredentials.AsNoTracking().SingleOrDefaultAsync(
            x => x.TerminalId == terminalId && x.CredentialHash == hash,
            cancellationToken);
        if (credential is null || credential.State != TerminalCredentialState.Active)
        {
            return TerminalCredentialValidationResult.Invalid("invalid_terminal_credential");
        }

        var terminal = await dbContext.Terminals.AsNoTracking().SingleOrDefaultAsync(x => x.Id == terminalId, cancellationToken);
        if (terminal is null || !terminal.IsActive || terminal.CredentialState != TerminalCredentialState.Active)
        {
            return TerminalCredentialValidationResult.Invalid("terminal_revoked");
        }

        return TerminalCredentialValidationResult.Valid(new TerminalSnapshot(
            terminal.Id,
            terminal.SiteId,
            terminal.IsActive,
            terminal.CredentialState == TerminalCredentialState.Active,
            terminal.LastAcceptedSequence));
    }

    internal static string ComputeHash(string credential) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(credential.Trim())));
}

public sealed class SqlTerminalManagementService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : ITerminalManagementService
{
    public async Task<TerminalSummary> RegisterAsync(
        Guid siteId,
        string name,
        string actorId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        if (!await dbContext.Sites.AnyAsync(x => x.Id == siteId && x.IsActive, cancellationToken))
        {
            throw new InvalidOperationException("site_not_found");
        }

        var normalizedName = name?.Trim() ?? string.Empty;
        if (await dbContext.Terminals.AnyAsync(x => x.SiteId == siteId && x.Name == normalizedName, cancellationToken))
        {
            throw new InvalidOperationException("terminal_name_exists");
        }

        var terminal = Terminal.Register(Guid.NewGuid(), siteId, normalizedName, now);
        dbContext.Terminals.Add(terminal);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId, "terminal.registered", nameof(Terminal), terminal.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(terminal);
    }

    public async Task<(TerminalSummary Terminal, string PlaintextCredential)> IssueCredentialAsync(
        Guid terminalId,
        string actorId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var terminal = await dbContext.Terminals.SingleOrDefaultAsync(x => x.Id == terminalId, cancellationToken)
            ?? throw new InvalidOperationException("terminal_not_found");
        var activeCredentials = await dbContext.TerminalCredentials
            .Where(x => x.TerminalId == terminalId && x.State == TerminalCredentialState.Active)
            .ToListAsync(cancellationToken);
        foreach (var credential in activeCredentials)
        {
            credential.Revoke(now);
        }

        var plaintext = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var newCredential = TerminalCredential.Create(
            Guid.NewGuid(),
            terminalId,
            SqlTerminalCredentialValidator.ComputeHash(plaintext),
            now);
        dbContext.TerminalCredentials.Add(newCredential);
        terminal.MarkCredentialState(TerminalCredentialState.Active, now);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId, "terminal.credential-issued", nameof(Terminal), terminal.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return (ToSummary(terminal), plaintext);
    }

    public async Task RevokeCredentialAsync(Guid terminalId, string actorId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var terminal = await dbContext.Terminals.SingleOrDefaultAsync(x => x.Id == terminalId, cancellationToken)
            ?? throw new InvalidOperationException("terminal_not_found");
        var credentials = await dbContext.TerminalCredentials
            .Where(x => x.TerminalId == terminalId && x.State == TerminalCredentialState.Active)
            .ToListAsync(cancellationToken);
        foreach (var credential in credentials)
        {
            credential.Revoke(now);
        }

        terminal.MarkCredentialState(TerminalCredentialState.Revoked, now);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId, "terminal.credential-revoked", nameof(Terminal), terminal.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static TerminalSummary ToSummary(Terminal terminal) => new(
        terminal.Id,
        terminal.SiteId,
        terminal.Name,
        terminal.IsActive,
        terminal.CredentialState == TerminalCredentialState.Active,
        terminal.LastAcceptedSequence,
        terminal.LastSeenAtUtc);
}
