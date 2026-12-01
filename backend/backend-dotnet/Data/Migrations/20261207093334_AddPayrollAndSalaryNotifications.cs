using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPayrollAndSalaryNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SalaryTemplateId",
                schema: "hrm",
                table: "staff",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "salary_email_outbox",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Recipient = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    Subject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Body = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_email_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "salary_periods",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SalaryPeriodStatus = table.Column<int>(type: "integer", nullable: false),
                    EstimatedWorkingDays = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_periods", x => x.Id);
                    table.CheckConstraint("ck_salary_period_dates", "\"StartDate\" <= \"EndDate\"");
                });

            migrationBuilder.CreateTable(
                name: "salary_templates",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_templates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "salary_results",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalaryPeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    SalaryTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_results", x => x.Id);
                    table.ForeignKey(
                        name: "FK_salary_results_salary_periods_SalaryPeriodId",
                        column: x => x.SalaryPeriodId,
                        principalSchema: "hrm",
                        principalTable: "salary_periods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_salary_results_salary_templates_SalaryTemplateId",
                        column: x => x.SalaryTemplateId,
                        principalSchema: "hrm",
                        principalTable: "salary_templates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "salary_template_items",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalaryTemplateId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    SalaryItemType = table.Column<int>(type: "integer", nullable: false),
                    DefaultAmount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: true),
                    Formula = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_template_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_salary_template_items_salary_templates_SalaryTemplateId",
                        column: x => x.SalaryTemplateId,
                        principalSchema: "hrm",
                        principalTable: "salary_templates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "salary_result_items",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalaryResultId = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_result_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_salary_result_items_salary_results_SalaryResultId",
                        column: x => x.SalaryResultId,
                        principalSchema: "hrm",
                        principalTable: "salary_results",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_salary_result_items_staff_StaffId",
                        column: x => x.StaffId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "salary_result_item_details",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalaryResultItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    SalaryTemplateItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    SalaryItemType = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_salary_result_item_details", x => x.Id);
                    table.ForeignKey(
                        name: "FK_salary_result_item_details_salary_result_items_SalaryResult~",
                        column: x => x.SalaryResultItemId,
                        principalSchema: "hrm",
                        principalTable: "salary_result_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_salary_result_item_details_salary_template_items_SalaryTemp~",
                        column: x => x.SalaryTemplateItemId,
                        principalSchema: "hrm",
                        principalTable: "salary_template_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "salary_periods",
                columns: new[] { "Id", "Code", "CreatedAt", "Description", "EndDate", "EstimatedWorkingDays", "Name", "SalaryPeriodStatus", "StartDate", "UpdatedAt", "Voided" },
                values: new object[] { new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1102"), "KL-DEMO-2026-12", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new DateOnly(2026, 12, 31), 22m, "Kỳ lương mẫu 12/2026", 1, new DateOnly(2026, 12, 1), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "salary_templates",
                columns: new[] { "Id", "Code", "CreatedAt", "Description", "Name", "UpdatedAt", "Voided" },
                values: new object[] { new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1101"), "LUONG-DEMO", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Mẫu lương theo ngày công", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false });

            migrationBuilder.UpdateData(
                schema: "hrm",
                table: "staff",
                keyColumn: "Id",
                keyValue: new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"),
                column: "SalaryTemplateId",
                value: new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1101"));

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "salary_template_items",
                columns: new[] { "Id", "Code", "CreatedAt", "DefaultAmount", "DisplayOrder", "Formula", "Name", "SalaryItemType", "SalaryTemplateId", "UpdatedAt", "Voided" },
                values: new object[,]
                {
                    { new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1111"), "LUONG_CO_BAN", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 1, null, "Lương cơ bản", 3, new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false },
                    { new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1112"), "SO_NGAY_CONG_THUC_TE", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 2, null, "Số ngày công thực tế", 3, new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false },
                    { new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1113"), "SO_NGAY_CONG_TIEU_CHUAN", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 3, null, "Số ngày công tiêu chuẩn", 3, new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false },
                    { new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1114"), "TONG_THU_NHAP", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 4, "LUONG_CO_BAN * SO_NGAY_CONG_THUC_TE / SO_NGAY_CONG_TIEU_CHUAN", "Tổng thu nhập", 2, new Guid("8e9b4353-90d2-4a78-a34a-7735c64d1101"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false }
                });

            migrationBuilder.CreateIndex(
                name: "IX_staff_SalaryTemplateId",
                schema: "hrm",
                table: "staff",
                column: "SalaryTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_salary_email_outbox_NextAttemptAt_Id",
                schema: "hrm",
                table: "salary_email_outbox",
                columns: new[] { "NextAttemptAt", "Id" },
                filter: "\"SentAt\" IS NULL AND \"FailedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_salary_periods_code",
                schema: "hrm",
                table: "salary_periods",
                column: "Code",
                unique: true,
                filter: "NOT \"Voided\"");

            migrationBuilder.CreateIndex(
                name: "IX_salary_result_item_details_SalaryTemplateItemId",
                schema: "hrm",
                table: "salary_result_item_details",
                column: "SalaryTemplateItemId");

            migrationBuilder.CreateIndex(
                name: "ux_salary_result_details_template_item",
                schema: "hrm",
                table: "salary_result_item_details",
                columns: new[] { "SalaryResultItemId", "SalaryTemplateItemId" },
                unique: true,
                filter: "NOT \"Voided\"");

            migrationBuilder.CreateIndex(
                name: "IX_salary_result_items_StaffId",
                schema: "hrm",
                table: "salary_result_items",
                column: "StaffId");

            migrationBuilder.CreateIndex(
                name: "ux_salary_result_items_staff",
                schema: "hrm",
                table: "salary_result_items",
                columns: new[] { "SalaryResultId", "StaffId" },
                unique: true,
                filter: "NOT \"Voided\"");

            migrationBuilder.CreateIndex(
                name: "IX_salary_results_SalaryTemplateId",
                schema: "hrm",
                table: "salary_results",
                column: "SalaryTemplateId");

            migrationBuilder.CreateIndex(
                name: "ux_salary_results_period_template",
                schema: "hrm",
                table: "salary_results",
                columns: new[] { "SalaryPeriodId", "SalaryTemplateId" },
                unique: true,
                filter: "NOT \"Voided\"");

            migrationBuilder.CreateIndex(
                name: "ux_salary_template_items_code",
                schema: "hrm",
                table: "salary_template_items",
                columns: new[] { "SalaryTemplateId", "Code" },
                unique: true,
                filter: "NOT \"Voided\"");

            migrationBuilder.CreateIndex(
                name: "ux_salary_templates_code",
                schema: "hrm",
                table: "salary_templates",
                column: "Code",
                unique: true,
                filter: "NOT \"Voided\"");

            migrationBuilder.AddForeignKey(
                name: "FK_staff_salary_templates_SalaryTemplateId",
                schema: "hrm",
                table: "staff",
                column: "SalaryTemplateId",
                principalSchema: "hrm",
                principalTable: "salary_templates",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                ALTER TABLE hrm.salary_templates ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.salary_template_items ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.salary_periods ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.salary_results ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.salary_result_items ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.salary_result_item_details ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.salary_email_outbox ENABLE ROW LEVEL SECURITY;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_staff_salary_templates_SalaryTemplateId",
                schema: "hrm",
                table: "staff");

            migrationBuilder.DropTable(
                name: "salary_email_outbox",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "salary_result_item_details",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "salary_result_items",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "salary_template_items",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "salary_results",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "salary_periods",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "salary_templates",
                schema: "hrm");

            migrationBuilder.DropIndex(
                name: "IX_staff_SalaryTemplateId",
                schema: "hrm",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "SalaryTemplateId",
                schema: "hrm",
                table: "staff");
        }
    }
}
