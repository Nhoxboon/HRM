using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonnelFilesAndCertificates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PersonId",
                schema: "hrm",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "file_descriptions",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ObjectKey = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Extension = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ContentSize = table.Column<long>(type: "bigint", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_file_descriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_file_descriptions_users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "hrm",
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "persons",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirstName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    LastName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DisplayName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    BirthPlace = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Gender = table.Column<int>(type: "integer", nullable: true),
                    PhoneNumber = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    IdNumber = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    IdNumberIssueBy = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    IdNumberIssueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    MaritalStatus = table.Column<int>(type: "integer", nullable: true),
                    TaxCode = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    EducationLevel = table.Column<int>(type: "integer", nullable: true),
                    Height = table.Column<double>(type: "double precision", nullable: true),
                    Weight = table.Column<double>(type: "double precision", nullable: true),
                    AvatarId = table.Column<Guid>(type: "uuid", nullable: true),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_persons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_persons_file_descriptions_AvatarId",
                        column: x => x.AvatarId,
                        principalSchema: "hrm",
                        principalTable: "file_descriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "certificates",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileId = table.Column<Guid>(type: "uuid", nullable: true),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_certificates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_certificates_file_descriptions_FileId",
                        column: x => x.FileId,
                        principalSchema: "hrm",
                        principalTable: "file_descriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_certificates_persons_PersonId",
                        column: x => x.PersonId,
                        principalSchema: "hrm",
                        principalTable: "persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "persons",
                columns: new[] { "Id", "AvatarId", "BirthDate", "BirthPlace", "CreatedAt", "DisplayName", "EducationLevel", "Email", "FirstName", "Gender", "Height", "IdNumber", "IdNumberIssueBy", "IdNumberIssueDate", "LastName", "MaritalStatus", "PhoneNumber", "TaxCode", "UpdatedAt", "Voided", "Weight" },
                values: new object[,]
                {
                    { new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0201"), null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Quản trị viên Demo", null, "demo-admin@example.invalid", null, null, null, null, null, null, null, null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, null },
                    { new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0202"), null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Quản lý Demo", null, "demo-manager@example.invalid", null, null, null, null, null, null, null, null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, null },
                    { new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0203"), null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Nhân sự Demo", null, "demo-hr@example.invalid", null, null, null, null, null, null, null, null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, null },
                    { new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"), null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Nhân viên Demo", null, "demo-employee@example.invalid", null, null, null, null, null, null, null, null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, null }
                });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "certificates",
                columns: new[] { "Id", "Code", "CreatedAt", "Description", "FileId", "Name", "PersonId", "UpdatedAt", "Voided" },
                values: new object[] { new Guid("e1cc11bc-4306-4056-9531-7d359181c601"), "CERT-DEMO", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, "Chứng chỉ đào tạo nội bộ", new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0204"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false });

            migrationBuilder.CreateIndex(
                name: "ux_users_person",
                schema: "hrm",
                table: "users",
                column: "PersonId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_certificates_FileId",
                schema: "hrm",
                table: "certificates",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "IX_certificates_PersonId",
                schema: "hrm",
                table: "certificates",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "ux_certificates_code",
                schema: "hrm",
                table: "certificates",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_file_descriptions_ObjectKey",
                schema: "hrm",
                table: "file_descriptions",
                column: "ObjectKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_file_descriptions_OwnerUserId",
                schema: "hrm",
                table: "file_descriptions",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_persons_AvatarId",
                schema: "hrm",
                table: "persons",
                column: "AvatarId");

            migrationBuilder.AddForeignKey(
                name: "FK_users_persons_PersonId",
                schema: "hrm",
                table: "users",
                column: "PersonId",
                principalSchema: "hrm",
                principalTable: "persons",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                ALTER TABLE hrm.file_descriptions ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.persons ENABLE ROW LEVEL SECURITY;
                ALTER TABLE hrm.certificates ENABLE ROW LEVEL SECURITY;

                UPDATE hrm.users AS account
                SET "PersonId" = demo.person_id
                FROM (VALUES
                    ('DEMO-ADMIN', 'demo-admin@example.invalid', '7a411dec-1482-4ad5-89c0-f0abd24a0201'::uuid),
                    ('DEMO-MANAGER', 'demo-manager@example.invalid', '7a411dec-1482-4ad5-89c0-f0abd24a0202'::uuid),
                    ('DEMO-HR', 'demo-hr@example.invalid', '7a411dec-1482-4ad5-89c0-f0abd24a0203'::uuid),
                    ('DEMO-EMPLOYEE', 'demo-employee@example.invalid', '7a411dec-1482-4ad5-89c0-f0abd24a0204'::uuid)
                ) AS demo(username, email, person_id)
                WHERE account."NormalizedUsername" = demo.username AND account."Email" = demo.email
                    AND account."PersonId" IS NULL AND NOT account."Voided";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_users_persons_PersonId",
                schema: "hrm",
                table: "users");

            migrationBuilder.DropTable(
                name: "certificates",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "persons",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "file_descriptions",
                schema: "hrm");

            migrationBuilder.DropIndex(
                name: "ux_users_person",
                schema: "hrm",
                table: "users");

            migrationBuilder.DropColumn(
                name: "PersonId",
                schema: "hrm",
                table: "users");
        }
    }
}
