namespace Attendance.Application.People;

public sealed record EmployeeSummary(
    Guid Id,
    string EmployeeNumber,
    string DisplayName,
    bool IsActive);

public interface IPeopleManagementService
{
    Task<EmployeeSummary> CreateEmployeeAsync(
        string employeeNumber,
        string displayName,
        string actorId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<EmployeeSummary>> SearchEmployeesAsync(
        string? search,
        bool includeInactive,
        int limit,
        CancellationToken cancellationToken);
}
