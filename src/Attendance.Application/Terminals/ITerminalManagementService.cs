namespace Attendance.Application.Terminals;

public sealed record TerminalSummary(
    Guid Id,
    Guid SiteId,
    string Name,
    bool IsActive,
    bool CredentialActive,
    long LastAcceptedSequence,
    DateTimeOffset? LastSeenAtUtc);

public interface ITerminalManagementService
{
    Task<TerminalSummary> RegisterAsync(
        Guid siteId,
        string name,
        string actorId,
        CancellationToken cancellationToken);

    Task<(TerminalSummary Terminal, string PlaintextCredential)> IssueCredentialAsync(
        Guid terminalId,
        string actorId,
        CancellationToken cancellationToken);

    Task RevokeCredentialAsync(Guid terminalId, string actorId, CancellationToken cancellationToken);
}
