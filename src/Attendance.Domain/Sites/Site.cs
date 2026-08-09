namespace Attendance.Domain.Sites;

public sealed class Site
{
    private Site()
    {
    }

    private Site(Guid id, string name, string timeZoneId, DateTimeOffset createdAtUtc)
    {
        Id = id;
        Name = Require(name, nameof(name), 200);
        TimeZoneId = Require(timeZoneId, nameof(timeZoneId), 128);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        UpdatedAtUtc = CreatedAtUtc;
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string TimeZoneId { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Site Create(Guid id, string name, string timeZoneId, DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Site identifier is required.", nameof(id));
        }

        return new Site(id, name, timeZoneId, createdAtUtc);
    }

    public void Update(string name, string timeZoneId, DateTimeOffset changedAtUtc)
    {
        Name = Require(name, nameof(name), 200);
        TimeZoneId = Require(timeZoneId, nameof(timeZoneId), 128);
        UpdatedAtUtc = changedAtUtc.ToUniversalTime();
    }

    public void SetActive(bool isActive, DateTimeOffset changedAtUtc)
    {
        IsActive = isActive;
        UpdatedAtUtc = changedAtUtc.ToUniversalTime();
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
