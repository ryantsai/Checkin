namespace Attendance.Application.Sites;

public sealed record SiteSummary(Guid Id, string Name, string TimeZoneId, bool IsActive);

public interface ISiteManagementService
{
    Task<SiteSummary> CreateSiteAsync(
        string name,
        string timeZoneId,
        string actorId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<SiteSummary>> ListSitesAsync(
        bool includeInactive,
        CancellationToken cancellationToken);
}
