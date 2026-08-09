namespace Attendance.Domain.Terminals;

public enum TerminalCredentialState
{
    Active = 1,
    Revoked = 2
}

public sealed class Terminal
{
    private Terminal()
    {
    }

    private Terminal(Guid id, Guid siteId, string name, DateTimeOffset createdAtUtc)
    {
        Id = id;
        SiteId = siteId;
        Name = Require(name, nameof(name), 200);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
        IsActive = true;
        CredentialState = TerminalCredentialState.Revoked;
    }

    public Guid Id { get; private set; }

    public Guid SiteId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public TerminalCredentialState CredentialState { get; private set; }

    public long LastAcceptedSequence { get; private set; }

    public DateTimeOffset? LastSeenAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Terminal Register(Guid id, Guid siteId, string name, DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Terminal and site identifiers are required.");
        }

        return new Terminal(id, siteId, name, createdAtUtc);
    }

    public void SetActive(bool isActive, DateTimeOffset changedAtUtc)
    {
        IsActive = isActive;
        UpdatedAtUtc = changedAtUtc.ToUniversalTime();
    }

    public void MarkCredentialState(TerminalCredentialState state, DateTimeOffset changedAtUtc)
    {
        CredentialState = state;
        UpdatedAtUtc = changedAtUtc.ToUniversalTime();
    }

    public void MarkAcceptedSequence(long sequence, DateTimeOffset seenAtUtc)
    {
        if (sequence > LastAcceptedSequence)
        {
            LastAcceptedSequence = sequence;
        }

        LastSeenAtUtc = seenAtUtc.ToUniversalTime();
        UpdatedAtUtc = LastSeenAtUtc.Value;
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
