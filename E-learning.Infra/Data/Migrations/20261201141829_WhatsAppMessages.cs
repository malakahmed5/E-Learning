using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ELearning.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "report_day",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "send_absence",
                table: "teacher_settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "send_exam_grade",
                table: "teacher_settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "send_missed_homework",
                table: "teacher_settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "send_monthly_report",
                table: "teacher_settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "whats_app_number",
                table: "teacher_settings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "parent_messages",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    student_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    to_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    event_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_parent_messages", x => x.id);
                    table.CheckConstraint("ck_parent_messages_kind", "kind BETWEEN 1 AND 4");
                    table.CheckConstraint("ck_parent_messages_status", "status BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "fk_parent_messages_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_teacher_settings_report_day",
                table: "teacher_settings",
                sql: "report_day BETWEEN 0 AND 28");

            migrationBuilder.CreateIndex(
                name: "ix_parent_messages_created_at",
                table: "parent_messages",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_parent_messages_event_key",
                table: "parent_messages",
                column: "event_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_parent_messages_student_id",
                table: "parent_messages",
                column: "student_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "parent_messages");

            migrationBuilder.DropCheckConstraint(
                name: "ck_teacher_settings_report_day",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "report_day",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "send_absence",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "send_exam_grade",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "send_missed_homework",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "send_monthly_report",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "whats_app_number",
                table: "teacher_settings");
        }
    }
}
