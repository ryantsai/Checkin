using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Reader.Worker.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReaderQueueAndRoster : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CardTechnology",
                table: "QueuedScanEvents",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<short>(
                name: "DeviceUtcOffsetMinutes",
                table: "QueuedScanEvents",
                type: "INTEGER",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<string>(
                name: "EventType",
                table: "QueuedScanEvents",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "CardPresented");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LeaseExpiresAtUtc",
                table: "QueuedScanEvents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LeaseId",
                table: "QueuedScanEvents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextAttemptAtUtc",
                table: "QueuedScanEvents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReaderName",
                table: "QueuedScanEvents",
                type: "TEXT",
                maxLength: 256,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<Guid>(
                name: "AssignmentId",
                table: "CachedCardAssignments",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EffectiveFromUtc",
                table: "CachedCardAssignments",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EffectiveToUtc",
                table: "CachedCardAssignments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QueuedManualAttendances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SiteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    Source = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    SyncStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    AttemptCount = table.Column<int>(type: "INTEGER", nullable: false),
                    LastAttemptAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LeaseId = table.Column<Guid>(type: "TEXT", nullable: true),
                    LeaseExpiresAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    ServerReasonCode = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    CentralRecordId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QueuedManualAttendances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RosterStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SiteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Cursor = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    RosterVersion = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LastRefreshAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RosterStates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TerminalSequenceStates",
                columns: table => new
                {
                    TerminalId = table.Column<Guid>(type: "TEXT", nullable: false),
                    NextSequence = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TerminalSequenceStates", x => x.TerminalId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QueuedScanEvents_LeaseExpiresAtUtc",
                table: "QueuedScanEvents",
                column: "LeaseExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_QueuedScanEvents_SyncStatus_NextAttemptAtUtc_TerminalSequence",
                table: "QueuedScanEvents",
                columns: new[] { "SyncStatus", "NextAttemptAtUtc", "TerminalSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_CachedCardAssignments_AssignmentId",
                table: "CachedCardAssignments",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_QueuedManualAttendances_LeaseExpiresAtUtc",
                table: "QueuedManualAttendances",
                column: "LeaseExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_QueuedManualAttendances_SyncStatus_NextAttemptAtUtc_OccurredAt",
                table: "QueuedManualAttendances",
                columns: new[] { "SyncStatus", "NextAttemptAtUtc", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RosterStates_SiteId",
                table: "RosterStates",
                column: "SiteId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QueuedManualAttendances");

            migrationBuilder.DropTable(
                name: "RosterStates");

            migrationBuilder.DropTable(
                name: "TerminalSequenceStates");

            migrationBuilder.DropIndex(
                name: "IX_QueuedScanEvents_LeaseExpiresAtUtc",
                table: "QueuedScanEvents");

            migrationBuilder.DropIndex(
                name: "IX_QueuedScanEvents_SyncStatus_NextAttemptAtUtc_TerminalSequence",
                table: "QueuedScanEvents");

            migrationBuilder.DropIndex(
                name: "IX_CachedCardAssignments_AssignmentId",
                table: "CachedCardAssignments");

            migrationBuilder.DropColumn(
                name: "CardTechnology",
                table: "QueuedScanEvents");

            migrationBuilder.DropColumn(
                name: "DeviceUtcOffsetMinutes",
                table: "QueuedScanEvents");

            migrationBuilder.DropColumn(
                name: "EventType",
                table: "QueuedScanEvents");

            migrationBuilder.DropColumn(
                name: "LeaseExpiresAtUtc",
                table: "QueuedScanEvents");

            migrationBuilder.DropColumn(
                name: "LeaseId",
                table: "QueuedScanEvents");

            migrationBuilder.DropColumn(
                name: "NextAttemptAtUtc",
                table: "QueuedScanEvents");

            migrationBuilder.DropColumn(
                name: "ReaderName",
                table: "QueuedScanEvents");

            migrationBuilder.DropColumn(
                name: "AssignmentId",
                table: "CachedCardAssignments");

            migrationBuilder.DropColumn(
                name: "EffectiveFromUtc",
                table: "CachedCardAssignments");

            migrationBuilder.DropColumn(
                name: "EffectiveToUtc",
                table: "CachedCardAssignments");
        }
    }
}
