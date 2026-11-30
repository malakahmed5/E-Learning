using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ELearning.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PaymentsMakeUpsCardsJoin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_attendance_records_status",
                table: "attendance_records");

            migrationBuilder.AddColumn<string>(
                name: "card_code",
                table: "students",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "make_up_for_date",
                table: "attendance_records",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "join_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    full_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    phone_number = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    parent_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    parent_whats_app = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    parent_consent = table.Column<bool>(type: "boolean", nullable: false),
                    grade_level = table.Column<int>(type: "integer", nullable: false),
                    preferred_group_id = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    decided_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    decided_by_user_id = table.Column<int>(type: "integer", nullable: true),
                    student_id = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_join_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_join_requests_groups_preferred_group_id",
                        column: x => x.preferred_group_id,
                        principalTable: "groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "lesson_payments",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    student_id = table.Column<int>(type: "integer", nullable: false),
                    lesson_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lesson_payments", x => x.id);
                    table.ForeignKey(
                        name: "fk_lesson_payments_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "teacher_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    payment_mode = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teacher_settings", x => x.id);
                    table.CheckConstraint("ck_teacher_settings_single_row", "id = 1");
                });

            migrationBuilder.CreateIndex(
                name: "ix_students_card_code",
                table: "students",
                column: "card_code",
                unique: true,
                filter: "card_code IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_attendance_records_status",
                table: "attendance_records",
                sql: "status BETWEEN 1 AND 4");

            migrationBuilder.CreateIndex(
                name: "ix_join_requests_phone_number",
                table: "join_requests",
                column: "phone_number",
                unique: true,
                filter: "status = 1");

            migrationBuilder.CreateIndex(
                name: "ix_join_requests_preferred_group_id",
                table: "join_requests",
                column: "preferred_group_id");

            migrationBuilder.CreateIndex(
                name: "ix_join_requests_status_created_at",
                table: "join_requests",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_lesson_payments_student_id_lesson_date",
                table: "lesson_payments",
                columns: new[] { "student_id", "lesson_date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "join_requests");

            migrationBuilder.DropTable(
                name: "lesson_payments");

            migrationBuilder.DropTable(
                name: "teacher_settings");

            migrationBuilder.DropIndex(
                name: "ix_students_card_code",
                table: "students");

            migrationBuilder.DropCheckConstraint(
                name: "ck_attendance_records_status",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "card_code",
                table: "students");

            migrationBuilder.DropColumn(
                name: "make_up_for_date",
                table: "attendance_records");

            migrationBuilder.AddCheckConstraint(
                name: "ck_attendance_records_status",
                table: "attendance_records",
                sql: "status BETWEEN 1 AND 3");
        }
    }
}
