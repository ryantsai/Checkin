using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Attendance.Application.Authorization;
using Attendance.Domain.Auditing;
using Attendance.Infrastructure.SqlServer.Persistence;
using Attendance.Server.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Server.Features.Admin;

public sealed class IdentityRoleAdministration(RoleManager<IdentityRole> roleManager) : IRoleAdministration
{
    private static readonly string[] BuiltInRoles =
    [
        AttendanceRoles.Administrator,
        AttendanceRoles.AttendanceManager,
        AttendanceRoles.Auditor,
        AttendanceRoles.ReadOnlyOperator
    ];

    public async Task<IReadOnlyCollection<string>> ListRolesAsync(CancellationToken cancellationToken)
    {
        var persisted = await roleManager.Roles.AsNoTracking()
            .Select(x => x.Name!)
            .ToListAsync(cancellationToken);
        return BuiltInRoles
            .Concat(persisted)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToArray();
    }

    internal async Task<bool> EnsureRoleAsync(string role, CancellationToken cancellationToken)
    {
        if (await roleManager.RoleExistsAsync(role))
        {
            return true;
        }

        var result = await roleManager.CreateAsync(new IdentityRole(role));
        return result.Succeeded || await roleManager.RoleExistsAsync(role);
    }
}

public sealed class IdentityUserAdministration(
    UserManager<ApplicationUser> userManager,
    IdentityRoleAdministration roleAdministration,
    IDbContextFactory<AttendanceDbContext> attendanceDbContextFactory,
    TimeProvider timeProvider,
    ILogger<IdentityUserAdministration> logger) : IUserAdministration
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    public async Task<IReadOnlyCollection<UserAdminSummary>> ListUsersAsync(CancellationToken cancellationToken)
    {
        var users = await userManager.Users.AsNoTracking().OrderBy(x => x.Email).ToListAsync(cancellationToken);
        var employeeIds = users.Where(x => x.EmployeeId.HasValue).Select(x => x.EmployeeId!.Value).Distinct().ToArray();
        var employeeLabels = new Dictionary<Guid, string>();
        if (employeeIds.Length > 0)
        {
            await using var attendanceDb = await attendanceDbContextFactory.CreateDbContextAsync(cancellationToken);
            employeeLabels = await attendanceDb.Employees.AsNoTracking()
                .Where(x => employeeIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => $"{x.EmployeeNumber} · {x.DisplayName}", cancellationToken);
        }

        var summaries = new List<UserAdminSummary>(users.Count);
        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            summaries.Add(ToSummary(user, roles, employeeLabels));
        }

        return summaries;
    }

    public async Task<UserAdminResult> CreateUserAsync(
        UserAdminCreateRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim() ?? string.Empty;
        if (!EmailValidator.IsValid(email))
        {
            return Failure("invalid_email");
        }

        if (request.EmployeeId.HasValue && !await EmployeeExistsAsync(request.EmployeeId.Value, cancellationToken))
        {
            return Failure("employee_not_found");
        }

        var user = new ApplicationUser
        {
            UserName = string.IsNullOrWhiteSpace(request.UserName) ? email : request.UserName.Trim(),
            Email = email,
            EmployeeId = request.EmployeeId,
            EmailConfirmed = false,
            LockoutEnabled = true
        };
        var result = await userManager.CreateAsync(user);
        if (!result.Succeeded)
        {
            return Failure(FirstError(result));
        }

        await RecordAuditAsync(actorId, "user.created", user, new { user.Email, user.EmployeeId }, cancellationToken);
        return new UserAdminResult(true, null, await BuildSummaryAsync(user, cancellationToken));
    }

    public async Task<UserAdminResult> SetActiveAsync(
        string userId,
        bool active,
        string actorId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Failure("user_not_found");
        }

        var result = await userManager.SetLockoutEndDateAsync(
            user,
            active ? null : DateTimeOffset.MaxValue);
        if (!result.Succeeded)
        {
            return Failure(FirstError(result));
        }

        await RecordAuditAsync(actorId, active ? "user.activated" : "user.deactivated", user, new { active }, cancellationToken);
        return new UserAdminResult(true, null, await BuildSummaryAsync(user, cancellationToken));
    }

    public async Task<UserAdminResult> LinkEmployeeAsync(
        string userId,
        Guid? employeeId,
        string actorId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Failure("user_not_found");
        }

        if (employeeId.HasValue && !await EmployeeExistsAsync(employeeId.Value, cancellationToken))
        {
            return Failure("employee_not_found");
        }

        user.EmployeeId = employeeId;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            return Failure(FirstError(result));
        }

        await RecordAuditAsync(actorId, "user.employee-linked", user, new { employeeId }, cancellationToken);
        return new UserAdminResult(true, null, await BuildSummaryAsync(user, cancellationToken));
    }

    public async Task<UserAdminResult> AssignRolesAsync(
        string userId,
        IReadOnlyCollection<string> roles,
        string actorId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Failure("user_not_found");
        }

        var normalizedRoles = roles
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        foreach (var role in normalizedRoles)
        {
            if (!await roleAdministration.EnsureRoleAsync(role, cancellationToken))
            {
                return Failure("role_unavailable");
            }
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        var remove = currentRoles.Except(normalizedRoles, StringComparer.OrdinalIgnoreCase).ToArray();
        var add = normalizedRoles.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToArray();
        if (remove.Length > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, remove);
            if (!removeResult.Succeeded)
            {
                return Failure(FirstError(removeResult));
            }
        }

        if (add.Length > 0)
        {
            var addResult = await userManager.AddToRolesAsync(user, add);
            if (!addResult.Succeeded)
            {
                return Failure(FirstError(addResult));
            }
        }

        await RecordAuditAsync(actorId, "user.roles-updated", user, new { roles = normalizedRoles }, cancellationToken);
        return new UserAdminResult(true, null, await BuildSummaryAsync(user, cancellationToken));
    }

    private async Task<bool> EmployeeExistsAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        await using var db = await attendanceDbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Employees.AsNoTracking().AnyAsync(x => x.Id == employeeId && x.IsActive, cancellationToken);
    }

    private async Task<UserAdminSummary> BuildSummaryAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        var employeeLabel = string.Empty;
        if (user.EmployeeId.HasValue)
        {
            await using var db = await attendanceDbContextFactory.CreateDbContextAsync(cancellationToken);
            employeeLabel = await db.Employees.AsNoTracking()
                .Where(x => x.Id == user.EmployeeId.Value)
                .Select(x => $"{x.EmployeeNumber} · {x.DisplayName}")
                .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;
        }

        return ToSummary(user, await userManager.GetRolesAsync(user),
            user.EmployeeId.HasValue && employeeLabel.Length > 0
                ? new Dictionary<Guid, string> { [user.EmployeeId.Value] = employeeLabel }
                : new Dictionary<Guid, string>());
    }

    private static UserAdminSummary ToSummary(
        ApplicationUser user,
        IEnumerable<string> roles,
        IReadOnlyDictionary<Guid, string> employeeLabels)
    {
        var active = !user.LockoutEnd.HasValue || user.LockoutEnd.Value <= DateTimeOffset.UtcNow;
        var label = user.EmployeeId.HasValue
            ? employeeLabels.GetValueOrDefault(user.EmployeeId.Value)
            : null;
        return new UserAdminSummary(user.Id, user.Email, user.UserName, active, user.EmployeeId, label, roles.OrderBy(x => x).ToArray());
    }

    private async Task RecordAuditAsync(
        string actorId,
        string action,
        ApplicationUser user,
        object data,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return;
        }

        try
        {
            await using var db = await attendanceDbContextFactory.CreateDbContextAsync(cancellationToken);
            db.AuditEntries.Add(AuditEntry.Create(
                Guid.NewGuid(),
                actorId,
                action,
                nameof(ApplicationUser),
                StableEntityId(user.Id),
                timeProvider.GetUtcNow(),
                dataJson: JsonSerializer.Serialize(new { userId = user.Id, data })));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Unable to append audit entry for identity action {Action}.", action);
        }
    }

    private static Guid StableEntityId(string userId)
    {
        if (Guid.TryParse(userId, out var id))
        {
            return id;
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(userId));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static UserAdminResult Failure(string code) => new(false, code, null, false);

    private static string FirstError(IdentityResult result) => result.Errors.Select(x => x.Code).FirstOrDefault() ?? "identity_operation_failed";
}
