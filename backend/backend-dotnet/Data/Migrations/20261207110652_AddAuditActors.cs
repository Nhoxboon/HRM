using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend_dotnet.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditActors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "users",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "users",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "user_roles",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "user_roles",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "system_configs",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "system_configs",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "staff_work_schedules",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "staff_work_schedules",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "staff_labour_agreements",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "staff_labour_agreements",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "staff",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "staff",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "salary_templates",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "salary_templates",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "salary_template_items",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "salary_template_items",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "salary_results",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "salary_results",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "salary_result_items",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "salary_result_items",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "salary_result_item_details",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "salary_result_item_details",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "salary_periods",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "salary_periods",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "roles",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "roles",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "recruitment_requests",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "recruitment_requests",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "positions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "positions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "persons",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "persons",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "file_descriptions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "file_descriptions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "face_registrations",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "face_registrations",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "departments",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "departments",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "certificates",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "certificates",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "hrm",
                table: "candidates",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "hrm",
                table: "candidates",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "users");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "users");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "user_roles");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "user_roles");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "system_configs");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "system_configs");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "staff_work_schedules");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "staff_work_schedules");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "staff_labour_agreements");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "staff_labour_agreements");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "salary_templates");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "salary_templates");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "salary_template_items");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "salary_template_items");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "salary_results");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "salary_results");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "salary_result_items");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "salary_result_items");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "salary_result_item_details");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "salary_result_item_details");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "salary_periods");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "salary_periods");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "roles");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "recruitment_requests");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "recruitment_requests");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "positions");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "positions");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "persons");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "persons");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "file_descriptions");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "file_descriptions");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "face_registrations");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "face_registrations");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "certificates");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "certificates");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "hrm",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "hrm",
                table: "candidates");
        }
    }
}
