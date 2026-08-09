using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace Attendance.Server.IntegrationTests;

public sealed class SqlServerSchemaTests
{
    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task Attendance_migrations_apply_to_disposable_sql_server()
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable("RUN_SQL_SERVER_INTEGRATION_TESTS"),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await using var sqlServer = new MsSqlBuilder(
            "mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sqlServer.StartAsync();

        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseSqlServer(sqlServer.GetConnectionString())
            .Options;

        await using var dbContext = new AttendanceDbContext(options);
        await dbContext.Database.MigrateAsync();

        Assert.True(await dbContext.Database.CanConnectAsync());
    }

    [Fact]
    public void Attendance_model_contains_immutable_scan_and_projection_tables()
    {
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new AttendanceDbContext(options);

        Assert.NotNull(dbContext.Model.FindEntityType(typeof(Attendance.Domain.ScanEvents.RawScanEvent)));
        Assert.NotNull(dbContext.Model.FindEntityType(typeof(Attendance.Domain.Attendance.AttendanceSession)));
        Assert.NotNull(dbContext.Model.FindEntityType(typeof(Attendance.Domain.Attendance.AttendanceProjectionWorkItem)));
        Assert.NotNull(dbContext.Model.FindEntityType(typeof(Attendance.Domain.Auditing.AuditEntry)));
    }
}
