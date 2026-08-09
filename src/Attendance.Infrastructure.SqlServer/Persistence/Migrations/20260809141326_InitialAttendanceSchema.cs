using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Infrastructure.SqlServer.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAttendanceSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "attendance");

            migrationBuilder.CreateTable(
                name: "AttendanceAdjustments",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdjustmentType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceAdjustments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RawScanEvents",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TerminalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TerminalSequence = table.Column<long>(type: "bigint", nullable: false),
                    CardIdentifier = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    EventType = table.Column<int>(type: "int", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DeviceUtcOffsetMinutes = table.Column<short>(type: "smallint", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RawScanEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceAdjustments_TargetId",
                schema: "attendance",
                table: "AttendanceAdjustments",
                column: "TargetId");

            migrationBuilder.CreateIndex(
                name: "IX_RawScanEvents_SiteId_OccurredAt",
                schema: "attendance",
                table: "RawScanEvents",
                columns: new[] { "SiteId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RawScanEvents_TerminalId_TerminalSequence",
                schema: "attendance",
                table: "RawScanEvents",
                columns: new[] { "TerminalId", "TerminalSequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceAdjustments",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "RawScanEvents",
                schema: "attendance");
        }
    }
}
