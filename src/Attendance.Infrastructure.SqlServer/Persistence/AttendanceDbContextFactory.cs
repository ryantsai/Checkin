using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Attendance.Infrastructure.SqlServer.Persistence;

public sealed class AttendanceDbContextFactory : IDesignTimeDbContextFactory<AttendanceDbContext>
{
    public AttendanceDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=Attendance;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new AttendanceDbContext(options);
    }
}
