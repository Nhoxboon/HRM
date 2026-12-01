using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffAndLabourAgreements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "StaffId",
                schema: "hrm",
                table: "positions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "staff",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffCode = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    RecruitmentDate = table.Column<DateOnly>(type: "date", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ApprenticeDays = table.Column<int>(type: "integer", nullable: true),
                    EmployeeStatus = table.Column<int>(type: "integer", nullable: false),
                    StaffPhase = table.Column<int>(type: "integer", nullable: false),
                    RequireAttendance = table.Column<bool>(type: "boolean", nullable: false),
                    AllowExternalIpTimekeeping = table.Column<bool>(type: "boolean", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff", x => x.Id);
                    table.ForeignKey(
                        name: "FK_staff_persons_Id",
                        column: x => x.Id,
                        principalSchema: "hrm",
                        principalTable: "persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "staff_labour_agreements",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: false),
                    LabourAgreementNumber = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ContractType = table.Column<int>(type: "integer", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DurationMonths = table.Column<int>(type: "integer", nullable: true),
                    WorkingHour = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    WorkingHourWeekMin = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Salary = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: true),
                    SignedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    AgreementStatus = table.Column<int>(type: "integer", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_labour_agreements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_staff_labour_agreements_staff_StaffId",
                        column: x => x.StaffId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // API ASP.NET Core là đường truy cập của React. Hai bảng không cấp policy cho client Data API.
            migrationBuilder.Sql("""ALTER TABLE hrm.staff ENABLE ROW LEVEL SECURITY;""");
            migrationBuilder.Sql("""ALTER TABLE hrm.staff_labour_agreements ENABLE ROW LEVEL SECURITY;""");

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "staff",
                columns: new[] { "Id", "AllowExternalIpTimekeeping", "ApprenticeDays", "CreatedAt", "EmployeeStatus", "RecruitmentDate", "RequireAttendance", "StaffCode", "StaffPhase", "StartDate", "UpdatedAt", "Voided" },
                values: new object[,]
                {
                    { new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0203"), false, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0, null, true, "NV-DEMO-02", 1, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false },
                    { new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"), false, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 0, null, true, "NV-DEMO-01", 1, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false }
                });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "staff_labour_agreements",
                columns: new[] { "Id", "AgreementStatus", "ContractType", "CreatedAt", "DurationMonths", "EndDate", "LabourAgreementNumber", "Salary", "SignedDate", "StaffId", "StartDate", "UpdatedAt", "Voided", "WorkingHour", "WorkingHourWeekMin" },
                values: new object[] { new Guid("7dfb01cb-f998-421d-90ac-6246487f0701"), 2, 5, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, "HD-DEMO-01", 15000000m, new DateOnly(2025, 12, 31), new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"), new DateOnly(2026, 1, 1), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, 8m, 40m });

            migrationBuilder.UpdateData(
                schema: "hrm",
                table: "positions",
                keyColumn: "Id",
                keyValue: new Guid("9f0bd5b1-6c97-45e4-9b48-d403787bfc01"),
                column: "StaffId",
                value: new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"));

            migrationBuilder.CreateIndex(
                name: "IX_positions_StaffId",
                schema: "hrm",
                table: "positions",
                column: "StaffId");

            migrationBuilder.CreateIndex(
                name: "ux_staff_code",
                schema: "hrm",
                table: "staff",
                column: "StaffCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_staff_labour_agreements_StaffId",
                schema: "hrm",
                table: "staff_labour_agreements",
                column: "StaffId");

            migrationBuilder.CreateIndex(
                name: "ux_labour_agreements_number",
                schema: "hrm",
                table: "staff_labour_agreements",
                column: "LabourAgreementNumber",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_positions_staff_StaffId",
                schema: "hrm",
                table: "positions",
                column: "StaffId",
                principalSchema: "hrm",
                principalTable: "staff",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_positions_staff_StaffId",
                schema: "hrm",
                table: "positions");

            migrationBuilder.DropTable(
                name: "staff_labour_agreements",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "staff",
                schema: "hrm");

            migrationBuilder.DropIndex(
                name: "IX_positions_StaffId",
                schema: "hrm",
                table: "positions");

            migrationBuilder.DropColumn(
                name: "StaffId",
                schema: "hrm",
                table: "positions");
        }
    }
}
