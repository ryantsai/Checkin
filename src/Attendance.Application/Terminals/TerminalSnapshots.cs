namespace Attendance.Application.Terminals;

public sealed record TerminalSnapshot(
    Guid Id,
    Guid SiteId,
    bool IsActive,
    bool CredentialActive,
    long LastAcceptedSequence);

public sealed record TerminalCredentialValidationResult(
    bool IsValid,
    TerminalSnapshot? Terminal,
    string? ReasonCode)
{
    public static TerminalCredentialValidationResult Invalid(string reasonCode) => new(false, null, reasonCode);

    public static TerminalCredentialValidationResult Valid(TerminalSnapshot terminal) => new(true, terminal, null);
}

public interface ITerminalCredentialValidator
{
    Task<TerminalCredentialValidationResult> ValidateAsync(
        Guid terminalId,
        string presentedCredential,
        CancellationToken cancellationToken);
}
