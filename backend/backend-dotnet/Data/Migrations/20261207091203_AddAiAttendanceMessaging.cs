using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAiAttendanceMessaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_attendance_receipts",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_attendance_receipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ai_attendance_receipts_staff_StaffId",
                        column: x => x.StaffId,
                        principalSchema: "hrm",
                        principalTable: "staff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "face_registrations",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AiEmbeddingId = table.Column<Guid>(type: "uuid", nullable: false),
                    PersonId = table.Column<Guid>(type: "uuid", nullable: false),
                    ObjectKey = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Angle = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ModelVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    Voided = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_face_registrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_face_registrations_persons_PersonId",
                        column: x => x.PersonId,
                        principalSchema: "hrm",
                        principalTable: "persons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "face_approval_outbox",
                schema: "hrm",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FaceRegistrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    ApprovedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_face_approval_outbox", x => x.Id);
                    table.ForeignKey(
                        name: "FK_face_approval_outbox_face_registrations_FaceRegistrationId",
                        column: x => x.FaceRegistrationId,
                        principalSchema: "hrm",
                        principalTable: "face_registrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_attendance_receipts_StaffId_EventKey",
                schema: "hrm",
                table: "ai_attendance_receipts",
                columns: new[] { "StaffId", "EventKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ai_attendance_receipts_StaffId_ReceivedAt",
                schema: "hrm",
                table: "ai_attendance_receipts",
                columns: new[] { "StaffId", "ReceivedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_face_approval_outbox_FaceRegistrationId",
                schema: "hrm",
                table: "face_approval_outbox",
                column: "FaceRegistrationId");

            migrationBuilder.CreateIndex(
                name: "ix_face_approval_outbox_pending",
                schema: "hrm",
                table: "face_approval_outbox",
                column: "Id",
                filter: " \"PublishedAt\" IS NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_face_registrations_AiEmbeddingId",
                schema: "hrm",
                table: "face_registrations",
                column: "AiEmbeddingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_face_registrations_PersonId",
                schema: "hrm",
                table: "face_registrations",
                column: "PersonId");

            migrationBuilder.Sql("""ALTER TABLE hrm.face_registrations ENABLE ROW LEVEL SECURITY;""");
            migrationBuilder.Sql("""ALTER TABLE hrm.ai_attendance_receipts ENABLE ROW LEVEL SECURITY;""");
            migrationBuilder.Sql("""ALTER TABLE hrm.face_approval_outbox ENABLE ROW LEVEL SECURITY;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_attendance_receipts",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "face_approval_outbox",
                schema: "hrm");

            migrationBuilder.DropTable(
                name: "face_registrations",
                schema: "hrm");
        }
    }
}
