using Attendance.Application.Attendance;
using Attendance.Application.Cards;
using Attendance.Application.People;
using Attendance.Application.Roster;
using Attendance.Application.ScanEvents;
using Attendance.Application.Sites;
using Attendance.Application.Terminals;
using Attendance.Infrastructure.SqlServer.Persistence;
using Attendance.Infrastructure.SqlServer.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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

        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddOptions<ScanIngestionOptions>()
            .Bind(configuration.GetSection("Attendance:ScanIngestion"))
            .Validate(options => options.MaxBatchSize is > 0 and <= 1000, "MaxBatchSize must be between 1 and 1000.")
            .Validate(options => options.MaximumClockSkew > TimeSpan.Zero, "MaximumClockSkew must be positive.")
            .ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<ScanIngestionOptions>>().Value);
        services.AddOptions<AttendanceProjectionWorkerOptions>()
            .Bind(configuration.GetSection("Attendance:ProjectionWorker"))
            .Validate(options => options.BatchSize is > 0 and <= 500, "Projection worker batch size must be between 1 and 500.")
            .Validate(options => options.PollInterval > TimeSpan.Zero, "Projection worker poll interval must be positive.")
            .Validate(options => options.LeaseDuration > TimeSpan.Zero, "Projection worker lease duration must be positive.")
            .ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<AttendanceProjectionWorkerOptions>>().Value);
        services.AddScoped<IScanEventIngestor, SqlScanEventIngestor>();
        services.AddScoped<SqlAttendanceDerivationService>();
        services.AddScoped<IAttendanceDerivationService>(sp => sp.GetRequiredService<SqlAttendanceDerivationService>());
        services.AddScoped<IAttendanceProjectionReconciler, SqlAttendanceProjectionReconciler>();
        services.AddScoped<IAttendanceProjectionRebuilder, SqlAttendanceProjectionRebuilder>();
        services.AddScoped<IAttendancePolicyManagementService, SqlAttendancePolicyManagementService>();
        services.AddScoped<IAttendanceCorrectionService, SqlAttendanceCorrectionService>();
        services.AddScoped<IManualAttendanceEntryService, SqlManualAttendanceEntryService>();
        services.AddScoped<ITerminalCredentialValidator, SqlTerminalCredentialValidator>();
        services.AddScoped<ITerminalManagementService, SqlTerminalManagementService>();
        services.AddScoped<IPeopleManagementService, SqlPeopleManagementService>();
        services.AddScoped<ISiteManagementService, SqlSiteManagementService>();
        services.AddScoped<ICardAssignmentService, SqlCardAssignmentService>();
        services.AddScoped<IRosterSyncService, SqlRosterSyncService>();
        services.AddHostedService<AttendanceProjectionBackgroundService>();

        return services;
    }
}
