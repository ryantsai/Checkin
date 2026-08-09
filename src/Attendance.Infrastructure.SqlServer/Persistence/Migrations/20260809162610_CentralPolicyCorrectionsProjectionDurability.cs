using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Attendance.Infrastructure.SqlServer.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CentralPolicyCorrectionsProjectionDurability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LeaseExpiresAtUtc",
                schema: "attendance",
                table: "AttendanceProjectionWorkItems",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LeaseId",
                schema: "attendance",
                table: "AttendanceProjectionWorkItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextAttemptAtUtc",
                schema: "attendance",
                table: "AttendanceProjectionWorkItems",
                type: "datetimeoffset",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ActivatedAtUtc",
                schema: "attendance",
                table: "AttendancePolicies",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActivatedBy",
                schema: "attendance",
                table: "AttendancePolicies",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayloadJson",
                schema: "attendance",
                table: "AttendanceAdjustments",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversesAdjustmentId",
                schema: "attendance",
                table: "AttendanceAdjustments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupersedesAdjustmentId",
                schema: "attendance",
                table: "AttendanceAdjustments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TargetType",
                schema: "attendance",
                table: "AttendanceAdjustments",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceAdjustments_TargetType_TargetId_CreatedAtUtc",
                schema: "attendance",
                table: "AttendanceAdjustments",
                columns: new[] { "TargetType", "TargetId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AttendanceAdjustments_TargetType_TargetId_CreatedAtUtc",
                schema: "attendance",
                table: "AttendanceAdjustments");

            migrationBuilder.DropColumn(
                name: "LeaseExpiresAtUtc",
                schema: "attendance",
                table: "AttendanceProjectionWorkItems");

            migrationBuilder.DropColumn(
                name: "LeaseId",
                schema: "attendance",
                table: "AttendanceProjectionWorkItems");

            migrationBuilder.DropColumn(
                name: "NextAttemptAtUtc",
                schema: "attendance",
                table: "AttendanceProjectionWorkItems");

            migrationBuilder.DropColumn(
                name: "ActivatedAtUtc",
                schema: "attendance",
                table: "AttendancePolicies");

            migrationBuilder.DropColumn(
                name: "ActivatedBy",
                schema: "attendance",
                table: "AttendancePolicies");

            migrationBuilder.DropColumn(
                name: "PayloadJson",
                schema: "attendance",
                table: "AttendanceAdjustments");

            migrationBuilder.DropColumn(
                name: "ReversesAdjustmentId",
                schema: "attendance",
                table: "AttendanceAdjustments");

            migrationBuilder.DropColumn(
                name: "SupersedesAdjustmentId",
                schema: "attendance",
                table: "AttendanceAdjustments");

            migrationBuilder.DropColumn(
                name: "TargetType",
                schema: "attendance",
                table: "AttendanceAdjustments");
        }
    }
}
