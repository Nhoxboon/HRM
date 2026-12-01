using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRecruitmentAndCandidates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "OwnerUserId",
                schema: "hrm",
                table: "file_descriptions",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "CvAccessId",
                schema: "hrm",
                table: "file_descriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublicCvPendingUntil",
                schema: "hrm",
                table: "file_descriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "recruitment_requests",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ProposalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Request = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    Description = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                    ProposerId = table.Column<Guid>(type: "uuid", nullable: false),
                    PositionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recruitment_requests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_recruitment_requests_positions_PositionId",
                        column: x => x.PositionId,
                        principalSchema: "hrm",
                        principalTable: "positions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recruitment_requests_staff_ProposerId",
                        column: x => x.ProposerId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "candidates",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PublicAccessId = table.Column<Guid>(type: "uuid", nullable: true),
                    CandidateCode = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    PositionId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecruitmentRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    IntroducerId = table.Column<Guid>(type: "uuid", nullable: true),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: true),
                    CvFileId = table.Column<Guid>(type: "uuid", nullable: true),
                    SubmissionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    InterviewDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PossibleWorkingDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OnboardDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DesiredPay = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: true),
                    WorkExperience = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                    CandidateStatus = table.Column<int>(type: "integer", nullable: false),
                    Score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candidates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_candidates_file_descriptions_CvFileId",
                        column: x => x.CvFileId,
                        principalSchema: "hrm",
                        principalTable: "file_descriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_candidates_persons_Id",
                        column: x => x.Id,
                        principalSchema: "hrm",
                        principalTable: "persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_candidates_positions_PositionId",
                        column: x => x.PositionId,
                        principalSchema: "hrm",
                        principalTable: "positions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_candidates_recruitment_requests_RecruitmentRequestId",
                        column: x => x.RecruitmentRequestId,
                        principalSchema: "hrm",
                        principalTable: "recruitment_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_candidates_staff_IntroducerId",
                        column: x => x.IntroducerId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_candidates_staff_StaffId",
                        column: x => x.StaffId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""ALTER TABLE hrm.recruitment_requests ENABLE ROW LEVEL SECURITY;""");
            migrationBuilder.Sql("""ALTER TABLE hrm.candidates ENABLE ROW LEVEL SECURITY;""");

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "persons",
                columns: new[] { "Id", "AvatarId", "BirthDate", "BirthPlace", "CreatedAt", "DisplayName", "EducationLevel", "Email", "FirstName", "Gender", "Height", "IdNumber", "IdNumberIssueBy", "IdNumberIssueDate", "LastName", "MaritalStatus", "PhoneNumber", "TaxCode", "UpdatedAt", "Voided", "Weight" },
                values: new object[] { new Guid("bd44a88b-85c5-4656-bae8-5497a31f0802"), null, null, null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Ứng viên Demo", null, "candidate-demo@example.invalid", "Demo", null, null, null, null, null, "Ứng viên", null, "0000000000", null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, null });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "recruitment_requests",
                columns: new[] { "Id", "Code", "CreatedAt", "Description", "Name", "PositionId", "ProposalDate", "ProposerId", "Request", "UpdatedAt", "Voided" },
                values: new object[] { new Guid("bd44a88b-85c5-4656-bae8-5497a31f0801"), "REQ-DEMO-01", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Tuyển kỹ sư phần mềm Demo", new Guid("9f0bd5b1-6c97-45e4-9b48-d403787bfc01"), new DateOnly(2026, 1, 1), new Guid("7a411dec-1482-4ad5-89c0-f0abd24a0203"), "Ứng viên có thể trình bày một dự án phần mềm đã thực hiện.", new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false });

            migrationBuilder.InsertData(
                schema: "hrm",
                table: "candidates",
                columns: new[] { "Id", "CandidateCode", "CandidateStatus", "CreatedAt", "CvFileId", "DesiredPay", "InterviewDate", "IntroducerId", "OnboardDate", "PositionId", "PossibleWorkingDate", "PublicAccessId", "RecruitmentRequestId", "Score", "StaffId", "SubmissionDate", "UpdatedAt", "Voided", "WorkExperience" },
                values: new object[] { new Guid("bd44a88b-85c5-4656-bae8-5497a31f0802"), "CAND-DEMO-01", 0, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, null, null, new Guid("9f0bd5b1-6c97-45e4-9b48-d403787bfc01"), null, null, new Guid("bd44a88b-85c5-4656-bae8-5497a31f0801"), null, null, new DateOnly(2026, 1, 2), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), false, null });

            migrationBuilder.CreateIndex(
                name: "IX_file_descriptions_CvAccessId",
                schema: "hrm",
                table: "file_descriptions",
                column: "CvAccessId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidates_IntroducerId",
                schema: "hrm",
                table: "candidates",
                column: "IntroducerId");

            migrationBuilder.CreateIndex(
                name: "IX_candidates_PositionId",
                schema: "hrm",
                table: "candidates",
                column: "PositionId");

            migrationBuilder.CreateIndex(
                name: "IX_candidates_PublicAccessId",
                schema: "hrm",
                table: "candidates",
                column: "PublicAccessId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidates_RecruitmentRequestId",
                schema: "hrm",
                table: "candidates",
                column: "RecruitmentRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_candidates_StaffId",
                schema: "hrm",
                table: "candidates",
                column: "StaffId");

            migrationBuilder.CreateIndex(
                name: "ux_candidates_code",
                schema: "hrm",
                table: "candidates",
                column: "CandidateCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_candidates_cv",
                schema: "hrm",
                table: "candidates",
                column: "CvFileId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_recruitment_requests_PositionId",
                schema: "hrm",
                table: "recruitment_requests",
                column: "PositionId");

            migrationBuilder.CreateIndex(
                name: "IX_recruitment_requests_ProposerId",
                schema: "hrm",
                table: "recruitment_requests",
                column: "ProposerId");

            migrationBuilder.CreateIndex(
                name: "ux_recruitment_requests_code",
                schema: "hrm",
                table: "recruitment_requests",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Mốc 7 yêu cầu mỗi tệp có tài khoản sở hữu. Tránh sửa hoặc xóa CV công khai khi rollback.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM hrm.file_descriptions WHERE "OwnerUserId" IS NULL) THEN
                        RAISE EXCEPTION 'Cannot roll back while anonymous CV metadata still exists.';
                    END IF;
                END;
                $$;
                """);

            migrationBuilder.DropTable(
                name: "candidates",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "recruitment_requests",
                schema: "hrm");

            migrationBuilder.DropIndex(
                name: "IX_file_descriptions_CvAccessId",
                schema: "hrm",
                table: "file_descriptions");

            migrationBuilder.DeleteData(
                schema: "hrm",
                table: "persons",
                keyColumn: "Id",
                keyValue: new Guid("bd44a88b-85c5-4656-bae8-5497a31f0802"));

            migrationBuilder.DropColumn(
                name: "CvAccessId",
                schema: "hrm",
                table: "file_descriptions");

            migrationBuilder.DropColumn(
                name: "PublicCvPendingUntil",
                schema: "hrm",
                table: "file_descriptions");

            migrationBuilder.AlterColumn<Guid>(
                name: "OwnerUserId",
                schema: "hrm",
                table: "file_descriptions",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
