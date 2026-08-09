using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Infrastructure.SqlServer.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProjectionWorkQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceProjectionWorkItems",
                schema: "attendance",
                columns: table => new
                {
                    RawScanEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    LastErrorCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    QueuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ProcessedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastAttemptAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceProjectionWorkItems", x => x.RawScanEventId);
                    table.ForeignKey(
                        name: "FK_AttendanceProjectionWorkItems_RawScanEvents_RawScanEventId",
                        column: x => x.RawScanEventId,
                        principalSchema: "attendance",
                        principalTable: "RawScanEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceProjectionWorkItems_Status_QueuedAtUtc",
                schema: "attendance",
                table: "AttendanceProjectionWorkItems",
                columns: new[] { "Status", "QueuedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceProjectionWorkItems",
                schema: "attendance");
        }
    }
}
