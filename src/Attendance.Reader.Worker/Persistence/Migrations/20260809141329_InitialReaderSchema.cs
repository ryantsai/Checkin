using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Reader.Worker.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialReaderSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CachedCardAssignments",
                columns: table => new
                {
                    CardIdentifier = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    EmployeeId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SiteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DisplayName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    RosterVersion = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CachedCardAssignments", x => x.CardIdentifier);
                });

            migrationBuilder.CreateTable(
                name: "QueuedScanEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SiteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TerminalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TerminalSequence = table.Column<long>(type: "INTEGER", nullable: false),
                    CardIdentifier = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    SyncStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                    LastAttemptAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    ServerReasonCode = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QueuedScanEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CachedCardAssignments_SiteId_IsActive",
                table: "CachedCardAssignments",
                columns: new[] { "SiteId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_QueuedScanEvents_SyncStatus_OccurredAt",
                table: "QueuedScanEvents",
                columns: new[] { "SyncStatus", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_QueuedScanEvents_TerminalId_TerminalSequence",
                table: "QueuedScanEvents",
                columns: new[] { "TerminalId", "TerminalSequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CachedCardAssignments");

            migrationBuilder.DropTable(
                name: "QueuedScanEvents");
        }
    }
}
