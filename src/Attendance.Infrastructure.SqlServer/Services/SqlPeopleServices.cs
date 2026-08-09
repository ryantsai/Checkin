using Attendance.Application.People;
using Attendance.Domain.Auditing;
using Attendance.Domain.People;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlPeopleManagementService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : IPeopleManagementService
{
    public async Task<EmployeeSummary> CreateEmployeeAsync(
        string employeeNumber,
        string displayName,
        string actorId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var normalizedNumber = employeeNumber?.Trim() ?? string.Empty;
        if (await dbContext.Employees.AnyAsync(x => x.EmployeeNumber == normalizedNumber, cancellationToken))
        {
            throw new InvalidOperationException("employee_number_exists");
        }

        var employee = Employee.Create(Guid.NewGuid(), normalizedNumber, displayName, now);
        dbContext.Employees.Add(employee);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId, "employee.created", nameof(Employee), employee.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(employee);
    }

    public async Task<IReadOnlyCollection<EmployeeSummary>> SearchEmployeesAsync(
        string? search,
        bool includeInactive,
        int limit,
        CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query = dbContext.Employees.AsNoTracking().AsQueryable();
        if (!includeInactive)
        {
            query = query.Where(x => x.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.EmployeeNumber.Contains(term) || x.DisplayName.Contains(term));
        }

        var employees = await query.OrderBy(x => x.EmployeeNumber).Take(limit).ToListAsync(cancellationToken);
        return employees.Select(ToSummary).ToArray();
    }

    private static EmployeeSummary ToSummary(Employee employee) => new(employee.Id, employee.EmployeeNumber, employee.DisplayName, employee.IsActive);
}
