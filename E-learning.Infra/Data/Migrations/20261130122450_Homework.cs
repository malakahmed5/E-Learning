using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ELearning.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Homework : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "answer_photos",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    student_id = table.Column<int>(type: "integer", nullable: false),
                    content_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    data = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_answer_photos", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "homeworks",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    grade_level = table.Column<int>(type: "integer", nullable: false),
                    close_hours_before = table.Column<int>(type: "integer", nullable: false),
                    quiz_question_count = table.Column<int>(type: "integer", nullable: false),
                    quiz_pass_percent = table.Column<int>(type: "integer", nullable: false),
                    quiz_max_attempts = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_homeworks", x => x.id);
                    table.CheckConstraint("ck_homeworks_close_hours", "close_hours_before BETWEEN 0 AND 72");
                    table.CheckConstraint("ck_homeworks_grade_level", "grade_level BETWEEN 1 AND 6");
                    table.CheckConstraint("ck_homeworks_quiz", "quiz_question_count BETWEEN 0 AND 30 AND quiz_pass_percent BETWEEN 0 AND 100 AND quiz_max_attempts BETWEEN 1 AND 10");
                });

            migrationBuilder.CreateTable(
                name: "homework_questions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    homework_id = table.Column<int>(type: "integer", nullable: false),
                    question_id = table.Column<int>(type: "integer", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    points = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_homework_questions", x => x.id);
                    table.CheckConstraint("ck_homework_questions_points", "points BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "fk_homework_questions_homeworks_homework_id",
                        column: x => x.homework_id,
                        principalTable: "homeworks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_homework_questions_questions_question_id",
                        column: x => x.question_id,
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "homework_targets",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    homework_id = table.Column<int>(type: "integer", nullable: false),
                    group_id = table.Column<int>(type: "integer", nullable: false),
                    lesson_date = table.Column<DateOnly>(type: "date", nullable: false),
                    opens_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    closes_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_homework_targets", x => x.id);
                    table.CheckConstraint("ck_homework_targets_window", "closes_at > opens_at");
                    table.ForeignKey(
                        name: "fk_homework_targets_groups_group_id",
                        column: x => x.group_id,
                        principalTable: "groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_homework_targets_homeworks_homework_id",
                        column: x => x.homework_id,
                        principalTable: "homeworks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "homework_submissions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    target_id = table.Column<int>(type: "integer", nullable: false),
                    student_id = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    submitted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    approved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    approved_by_user_id = table.Column<int>(type: "integer", nullable: true),
                    score = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    max_score = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_homework_submissions", x => x.id);
                    table.CheckConstraint("ck_homework_submissions_status", "status BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "fk_homework_submissions_homework_targets_target_id",
                        column: x => x.target_id,
                        principalTable: "homework_targets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_homework_submissions_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "homework_answers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    submission_id = table.Column<int>(type: "integer", nullable: false),
                    question_id = table.Column<int>(type: "integer", nullable: false),
                    choice_number = table.Column<int>(type: "integer", nullable: true),
                    true_false = table.Column<bool>(type: "boolean", nullable: true),
                    text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    photo_id = table.Column<int>(type: "integer", nullable: true),
                    awarded_points = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                    graded_by_user_id = table.Column<int>(type: "integer", nullable: true),
                    graded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_homework_answers", x => x.id);
                    table.ForeignKey(
                        name: "fk_homework_answers_answer_photos_photo_id",
                        column: x => x.photo_id,
                        principalTable: "answer_photos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_homework_answers_homework_submissions_submission_id",
                        column: x => x.submission_id,
                        principalTable: "homework_submissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_homework_answers_questions_question_id",
                        column: x => x.question_id,
                        principalTable: "questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_answer_photos_student_id",
                table: "answer_photos",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ix_homework_answers_photo_id",
                table: "homework_answers",
                column: "photo_id");

            migrationBuilder.CreateIndex(
                name: "ix_homework_answers_question_id",
                table: "homework_answers",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "ix_homework_answers_submission_id_question_id",
                table: "homework_answers",
                columns: new[] { "submission_id", "question_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_homework_questions_homework_id_question_id",
                table: "homework_questions",
                columns: new[] { "homework_id", "question_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_homework_questions_question_id",
                table: "homework_questions",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "ix_homework_submissions_student_id",
                table: "homework_submissions",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ix_homework_submissions_target_id_student_id",
                table: "homework_submissions",
                columns: new[] { "target_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_homework_targets_group_id_lesson_date",
                table: "homework_targets",
                columns: new[] { "group_id", "lesson_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_homework_targets_homework_id",
                table: "homework_targets",
                column: "homework_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "homework_answers");

            migrationBuilder.DropTable(
                name: "homework_questions");

            migrationBuilder.DropTable(
                name: "answer_photos");

            migrationBuilder.DropTable(
                name: "homework_submissions");

            migrationBuilder.DropTable(
                name: "homework_targets");

            migrationBuilder.DropTable(
                name: "homeworks");
        }
    }
}
