namespace Attendance.Server.Api;

using System.Security.Claims;

public sealed record EmployeeCreateRequest(string EmployeeNumber, string DisplayName);

public sealed record SiteCreateRequest(string Name, string TimeZoneId);

public sealed record TerminalCreateRequest(Guid SiteId, string Name);

public sealed record CardAssignmentCreateRequest(
    string CardIdentifier,
    Guid EmployeeId,
    Guid SiteId,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc);

public static class ApiCardIdentifier
{
    public static string Mask(string? cardIdentifier)
    {
        var normalized = cardIdentifier?.Trim() ?? string.Empty;
        return normalized.Length <= 4
            ? new string('*', normalized.Length)
            : new string('*', normalized.Length - 4) + normalized[^4..];
    }
}

public static class ProblemDetailsFactory
{
    public static object Create(string title, string detail) => new
    {
        type = "https://attendance.local/problems/validation",
        title,
        detail,
        status = 409
    };
}

public static class ApiActor
{
    public static string? GetCurrentActor(HttpContext context) =>
        context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.Identity?.Name;
}
