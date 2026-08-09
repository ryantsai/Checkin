using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Infrastructure.SqlServer.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CentralAttendanceMvp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "EventType",
                schema: "attendance",
                table: "RawScanEvents",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.CreateTable(
                name: "AuditEntries",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DataJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Employees",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Employees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sites",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sites", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceExceptions",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RawScanEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsResolved = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceExceptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceExceptions_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "attendance",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceExceptions_RawScanEvents_RawScanEventId",
                        column: x => x.RawScanEventId,
                        principalSchema: "attendance",
                        principalTable: "RawScanEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceExceptions_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendancePolicies",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Mode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DuplicateWindow = table.Column<TimeSpan>(type: "time", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendancePolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendancePolicies_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CardAssignments",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CardIdentifier = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AssignedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CardAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CardAssignments_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "attendance",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CardAssignments_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeSiteAssignments",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EffectiveToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeSiteAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeSiteAssignments_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "attendance",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeSiteAssignments_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ManualAttendanceEntries",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManualAttendanceEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManualAttendanceEntries_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "attendance",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManualAttendanceEntries_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Terminals",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CredentialState = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    LastAcceptedSequence = table.Column<long>(type: "bigint", nullable: false),
                    LastSeenAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Terminals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Terminals_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceSessions",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ExceptionCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PolicyVersion = table.Column<int>(type: "int", nullable: false),
                    CalculatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceSessions_AttendancePolicies_PolicyId",
                        column: x => x.PolicyId,
                        principalSchema: "attendance",
                        principalTable: "AttendancePolicies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceSessions_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalSchema: "attendance",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceSessions_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RosterChanges",
                schema: "attendance",
                columns: table => new
                {
                    Sequence = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RosterChanges", x => x.Sequence);
                    table.ForeignKey(
                        name: "FK_RosterChanges_CardAssignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalSchema: "attendance",
                        principalTable: "CardAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RosterChanges_Sites_SiteId",
                        column: x => x.SiteId,
                        principalSchema: "attendance",
                        principalTable: "Sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TerminalCredentials",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TerminalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CredentialHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    State = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TerminalCredentials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TerminalCredentials_Terminals_TerminalId",
                        column: x => x.TerminalId,
                        principalSchema: "attendance",
                        principalTable: "Terminals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceSessionEvents",
                schema: "attendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RawScanEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ManualEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceSessionEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceSessionEvents_AttendanceSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "attendance",
                        principalTable: "AttendanceSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AttendanceSessionEvents_ManualAttendanceEntries_ManualEntryId",
                        column: x => x.ManualEntryId,
                        principalSchema: "attendance",
                        principalTable: "ManualAttendanceEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceSessionEvents_RawScanEvents_RawScanEventId",
                        column: x => x.RawScanEventId,
                        principalSchema: "attendance",
                        principalTable: "RawScanEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExceptions_EmployeeId",
                schema: "attendance",
                table: "AttendanceExceptions",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExceptions_RawScanEventId",
                schema: "attendance",
                table: "AttendanceExceptions",
                column: "RawScanEventId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExceptions_SiteId_IsResolved_CreatedAtUtc",
                schema: "attendance",
                table: "AttendanceExceptions",
                columns: new[] { "SiteId", "IsResolved", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendancePolicies_SiteId_Version",
                schema: "attendance",
                table: "AttendancePolicies",
                columns: new[] { "SiteId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessionEvents_ManualEntryId",
                schema: "attendance",
                table: "AttendanceSessionEvents",
                column: "ManualEntryId",
                unique: true,
                filter: "[ManualEntryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessionEvents_RawScanEventId",
                schema: "attendance",
                table: "AttendanceSessionEvents",
                column: "RawScanEventId",
                unique: true,
                filter: "[RawScanEventId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessionEvents_SessionId",
                schema: "attendance",
                table: "AttendanceSessionEvents",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessions_EmployeeId_SiteId_StartUtc",
                schema: "attendance",
                table: "AttendanceSessions",
                columns: new[] { "EmployeeId", "SiteId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessions_EmployeeId_SiteId_Status",
                schema: "attendance",
                table: "AttendanceSessions",
                columns: new[] { "EmployeeId", "SiteId", "Status" },
                filter: "[Status] = 'Open'");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessions_PolicyId",
                schema: "attendance",
                table: "AttendanceSessions",
                column: "PolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSessions_SiteId",
                schema: "attendance",
                table: "AttendanceSessions",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_EntityType_EntityId_CreatedAtUtc",
                schema: "attendance",
                table: "AuditEntries",
                columns: new[] { "EntityType", "EntityId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CardAssignments_CardIdentifier_EffectiveFromUtc",
                schema: "attendance",
                table: "CardAssignments",
                columns: new[] { "CardIdentifier", "EffectiveFromUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CardAssignments_EmployeeId_SiteId_EffectiveFromUtc",
                schema: "attendance",
                table: "CardAssignments",
                columns: new[] { "EmployeeId", "SiteId", "EffectiveFromUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CardAssignments_SiteId",
                schema: "attendance",
                table: "CardAssignments",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_EmployeeNumber",
                schema: "attendance",
                table: "Employees",
                column: "EmployeeNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSiteAssignments_EmployeeId_SiteId_EffectiveFromUtc",
                schema: "attendance",
                table: "EmployeeSiteAssignments",
                columns: new[] { "EmployeeId", "SiteId", "EffectiveFromUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSiteAssignments_SiteId",
                schema: "attendance",
                table: "EmployeeSiteAssignments",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_ManualAttendanceEntries_EmployeeId_SiteId_OccurredAt",
                schema: "attendance",
                table: "ManualAttendanceEntries",
                columns: new[] { "EmployeeId", "SiteId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ManualAttendanceEntries_SiteId",
                schema: "attendance",
                table: "ManualAttendanceEntries",
                column: "SiteId");

            migrationBuilder.CreateIndex(
                name: "IX_RosterChanges_AssignmentId",
                schema: "attendance",
                table: "RosterChanges",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_RosterChanges_SiteId_Sequence",
                schema: "attendance",
                table: "RosterChanges",
                columns: new[] { "SiteId", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_Sites_Name",
                schema: "attendance",
                table: "Sites",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TerminalCredentials_CredentialHash",
                schema: "attendance",
                table: "TerminalCredentials",
                column: "CredentialHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TerminalCredentials_TerminalId",
                schema: "attendance",
                table: "TerminalCredentials",
                column: "TerminalId");

            migrationBuilder.CreateIndex(
                name: "IX_Terminals_SiteId_Name",
                schema: "attendance",
                table: "Terminals",
                columns: new[] { "SiteId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_RawScanEvents_Sites_SiteId",
                schema: "attendance",
                table: "RawScanEvents",
                column: "SiteId",
                principalSchema: "attendance",
                principalTable: "Sites",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RawScanEvents_Terminals_TerminalId",
                schema: "attendance",
                table: "RawScanEvents",
                column: "TerminalId",
                principalSchema: "attendance",
                principalTable: "Terminals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RawScanEvents_Sites_SiteId",
                schema: "attendance",
                table: "RawScanEvents");

            migrationBuilder.DropForeignKey(
                name: "FK_RawScanEvents_Terminals_TerminalId",
                schema: "attendance",
                table: "RawScanEvents");

            migrationBuilder.DropTable(
                name: "AttendanceExceptions",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "AttendanceSessionEvents",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "AuditEntries",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "EmployeeSiteAssignments",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "RosterChanges",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "TerminalCredentials",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "AttendanceSessions",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "ManualAttendanceEntries",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "CardAssignments",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "Terminals",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "AttendancePolicies",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "Employees",
                schema: "attendance");

            migrationBuilder.DropTable(
                name: "Sites",
                schema: "attendance");

            migrationBuilder.AlterColumn<int>(
                name: "EventType",
                schema: "attendance",
                table: "RawScanEvents",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);
        }
    }
}
