using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddManualFaceRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "AiEmbeddingId",
                schema: "hrm",
                table: "face_registrations",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "ManualImageId",
                schema: "hrm",
                table: "face_registrations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_face_registrations_ManualImageId",
                schema: "hrm",
                table: "face_registrations",
                column: "ManualImageId");

            migrationBuilder.AddForeignKey(
                name: "FK_face_registrations_file_descriptions_ManualImageId",
                schema: "hrm",
                table: "face_registrations",
                column: "ManualImageId",
                principalSchema: "hrm",
                principalTable: "file_descriptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM hrm.face_registrations WHERE "AiEmbeddingId" IS NULL) THEN
                        RAISE EXCEPTION 'Cannot roll back while manual face registrations exist';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_face_registrations_file_descriptions_ManualImageId",
                schema: "hrm",
                table: "face_registrations");

            migrationBuilder.DropIndex(
                name: "IX_face_registrations_ManualImageId",
                schema: "hrm",
                table: "face_registrations");

            migrationBuilder.DropColumn(
                name: "ManualImageId",
                schema: "hrm",
                table: "face_registrations");

            migrationBuilder.AlterColumn<Guid>(
                name: "AiEmbeddingId",
                schema: "hrm",
                table: "face_registrations",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
