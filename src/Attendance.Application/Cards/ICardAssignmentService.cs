namespace Attendance.Application.Cards;

public sealed record CardAssignmentSummary(
    Guid Id,
    string CardIdentifier,
    Guid EmployeeId,
    Guid SiteId,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc);

public interface ICardAssignmentService
{
    Task<CardAssignmentSummary> AssignAsync(
        string cardIdentifier,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc,
        string actorId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<CardAssignmentSummary>> ListForSiteAsync(
        Guid siteId,
        CancellationToken cancellationToken);
}
