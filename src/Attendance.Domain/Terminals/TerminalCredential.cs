namespace Attendance.Domain.Terminals;

public sealed class TerminalCredential
{
    private TerminalCredential()
    {
    }

    private TerminalCredential(
        Guid id,
        Guid terminalId,
        string credentialHash,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        TerminalId = terminalId;
        CredentialHash = Require(credentialHash, nameof(credentialHash), 256);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        State = TerminalCredentialState.Active;
    }

    public Guid Id { get; private set; }

    public Guid TerminalId { get; private set; }

    public string CredentialHash { get; private set; } = string.Empty;

    public TerminalCredentialState State { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public static TerminalCredential Create(Guid id, Guid terminalId, string credentialHash, DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || terminalId == Guid.Empty)
        {
            throw new ArgumentException("Credential and terminal identifiers are required.");
        }

        return new TerminalCredential(id, terminalId, credentialHash, createdAtUtc);
    }

    public void Revoke(DateTimeOffset revokedAtUtc)
    {
        State = TerminalCredentialState.Revoked;
        RevokedAtUtc = revokedAtUtc.ToUniversalTime();
    }

    private static string Require(string value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A value is required.", parameterName);
        }

        var normalized = value.Trim();
        return normalized.Length > maxLength
            ? throw new ArgumentOutOfRangeException(parameterName, $"Value cannot exceed {maxLength} characters.")
            : normalized;
    }
}
