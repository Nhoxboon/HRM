using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPositionsAndSystemConfigs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "positions",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsMain = table.Column<bool>(type: "boolean", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_positions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_positions_departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalSchema: "hrm",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "system_configs",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    ConfigKey = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ConfigValue = table.Column<string>(type: "character varying(2222)", maxLength: 2222, nullable: true),
                    NumberOfZero = table.Column<int>(type: "integer", nullable: true),
                    Note = table.Column<string>(type: "character varying(2222)", maxLength: 2222, nullable: true),
                    ConfigType = table.Column<int>(type: "integer", nullable: true),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_system_configs", x => x.Id);
                });

            migrationBuilder.Sql("""
                ALTER TABLE hrm.positions ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.system_configs ENABLE ROW LEVEL SECURITY;
                """);

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "positions",
                columns: new[] { "Id", "Code", "CreatedAt", "DepartmentId", "Description", "IsMain", "Name", "UpdatedAt", "Voided" },
                values: new object[,]
                {
                    { new Guid("9f0bd5b1-6c97-45e4-9b48-d403787bfc01"), "POS-DEV", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("9fe6ef18-4d2f-4464-8f49-9965c868a2bf"), null, true, "Kỹ sư phần mềm", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false },
                    { new Guid("9f0bd5b1-6c97-45e4-9b48-d403787bfc02"), "POS-HR", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("27954a5c-a433-4841-b18f-cd0655ea2e1e"), null, false, "Chuyên viên nhân sự", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false }
                });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "system_configs",
                columns: new[] { "Id", "Code", "ConfigKey", "ConfigType", "ConfigValue", "CreatedAt", "Description", "Name", "Note", "NumberOfZero", "UpdatedAt", "Voided" },
                values: new object[,]
                {
                    { new Guid("0a3913a9-4a15-4404-b9c6-3a57515a4101"), "CFG-SAMPLE-NAME", "DEMO_SYSTEM_NAME", 1, "HRM-AI", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Tên hiển thị hệ thống", null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false },
                    { new Guid("0a3913a9-4a15-4404-b9c6-3a57515a4102"), "CFG-SAMPLE-ZONE", "DEMO_DISPLAY_TIME_ZONE", 3, "Asia/Ho_Chi_Minh", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Múi giờ hiển thị", null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false }
                });

            migrationBuilder.CreateIndex(
                name: "IX_positions_DepartmentId",
                schema: "hrm",
                table: "positions",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "ux_positions_code",
                schema: "hrm",
                table: "positions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_system_configs_code",
                schema: "hrm",
                table: "system_configs",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_system_configs_key",
                schema: "hrm",
                table: "system_configs",
                column: "ConfigKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "positions",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "system_configs",
                schema: "hrm");
        }
    }
}
