using Microsoft.Extensions.DependencyInjection;
using Attendance.Server.Features.Admin.Localization;

namespace Attendance.Server.Features.Admin;

public static class AdminServiceCollectionExtensions
{
    public static IServiceCollection AddAdminPresentation(this IServiceCollection services)
    {
        services.AddScoped<IAdminQueryService, AdminQueryService>();
        services.AddScoped<IdentityRoleAdministration>();
        services.AddScoped<IRoleAdministration>(sp => sp.GetRequiredService<IdentityRoleAdministration>());
        services.AddScoped<IUserAdministration, IdentityUserAdministration>();
        services.AddLocalization();
        services.AddScoped<AdminCultureService>();
        services.AddScoped<AdminText>();
        return services;
    }
}
