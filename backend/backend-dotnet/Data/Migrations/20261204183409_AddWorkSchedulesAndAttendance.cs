using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkSchedulesAndAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "staff_work_schedules",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: false),
                    CoordinatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    WorkingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftWorkType = table.Column<int>(type: "integer", nullable: false),
                    ShiftWorkStatus = table.Column<int>(type: "integer", nullable: false),
                    CheckIn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CheckOut = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsLocked = table.Column<bool>(type: "boolean", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_work_schedules", x => x.Id);
                    table.CheckConstraint("ck_work_schedules_check_times", " \"CheckOut\" IS NULL OR (\"CheckIn\" IS NOT NULL AND \"CheckOut\" >= \"CheckIn\") ");
                    table.CheckConstraint("ck_work_schedules_shift_values", " \"ShiftWorkType\" BETWEEN 1 AND 3 AND \"ShiftWorkStatus\" BETWEEN 1 AND 6 ");
                    table.ForeignKey(
                        name: "FK_staff_work_schedules_staff_CoordinatorId",
                        column: x => x.CoordinatorId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_staff_work_schedules_staff_StaffId",
                        column: x => x.StaffId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""ALTER TABLE hrm.staff_work_schedules ENABLE ROW LEVEL SECURITY;""");

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "staff_work_schedules",
                columns: new[] { "Id", "CheckIn", "CheckOut", "CoordinatorId", "CreatedAt", "IsLocked", "ShiftWorkStatus", "ShiftWorkType", "StaffId", "UpdatedAt", "Voided", "WorkingDate" },
                values: new object[,]
                {
                    { new Guid("721da963-62c9-4f56-88d2-94da5e530901"), new DateTimeOffset(new DateTime(2026, 12, 1, 1, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 12, 1, 5, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0203"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, 4, 1, new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, new DateOnly(2026, 12, 1) },
                    { new Guid("721da963-62c9-4f56-88d2-94da5e530902"), new DateTimeOffset(new DateTime(2026, 12, 2, 1, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 12, 2, 10, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0203"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, 4, 3, new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, new DateOnly(2026, 12, 2) },
                    { new Guid("721da963-62c9-4f56-88d2-94da5e530903"), null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, 1, 2, new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0203"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, new DateOnly(2026, 12, 2) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_staff_work_schedules_CoordinatorId",
                schema: "hrm",
                table: "staff_work_schedules",
                column: "CoordinatorId");

            migrationBuilder.CreateIndex(
                name: "IX_staff_work_schedules_WorkingDate",
                schema: "hrm",
                table: "staff_work_schedules",
                column: "WorkingDate");

            migrationBuilder.CreateIndex(
                name: "ux_staff_work_schedules_staff_date_active",
                schema: "hrm",
                table: "staff_work_schedules",
                columns: new[] { "StaffId", "WorkingDate" },
                unique: true,
                filter: "NOT \"Voided\" ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "staff_work_schedules",
                schema: "hrm");
        }
    }
}
