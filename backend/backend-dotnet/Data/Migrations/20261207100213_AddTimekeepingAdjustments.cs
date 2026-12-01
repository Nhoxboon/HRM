using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTimekeepingAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_work_schedules_shift_values",
                schema: "hrm",
                table: "staff_work_schedules");

            migrationBuilder.AddColumn<string>(
                name: "AttendanceNote",
                schema: "hrm",
                table: "staff_work_schedules",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_schedules_leave_times",
                schema: "hrm",
                table: "staff_work_schedules",
                sql: " \"ShiftWorkStatus\" <> 7 OR (\"CheckIn\" IS NULL AND \"CheckOut\" IS NULL) ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_schedules_shift_values",
                schema: "hrm",
                table: "staff_work_schedules",
                sql: " \"ShiftWorkType\" BETWEEN 1 AND 3 AND \"ShiftWorkStatus\" BETWEEN 1 AND 7 ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_work_schedules_leave_times",
                schema: "hrm",
                table: "staff_work_schedules");

            migrationBuilder.DropCheckConstraint(
                name: "ck_work_schedules_shift_values",
                schema: "hrm",
                table: "staff_work_schedules");

            migrationBuilder.DropColumn(
                name: "AttendanceNote",
                schema: "hrm",
                table: "staff_work_schedules");

            migrationBuilder.Sql("""
                UPDATE hrm.staff_work_schedules SET "ShiftWorkStatus" = 5 WHERE "ShiftWorkStatus" = 7;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_work_schedules_shift_values",
                schema: "hrm",
                table: "staff_work_schedules",
                sql: " \"ShiftWorkType\" BETWEEN 1 AND 3 AND \"ShiftWorkStatus\" BETWEEN 1 AND 6 ");
        }
    }
}
