using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Attendance.Infrastructure.SqlServer;

public static class DependencyInjection
{
    public static IServiceCollection AddAttendanceSqlServer(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not configured.");

        services.AddDbContextFactory<AttendanceDbContext>(options =>
            options.UseSqlServer(connectionString));

        return services;
    }
}
