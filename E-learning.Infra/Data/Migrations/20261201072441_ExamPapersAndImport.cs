using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ELearning.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExamPapersAndImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "chapter_id",
                table: "questions",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<bool>(
                name: "is_answer_sheet",
                table: "questions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "paper_id",
                table: "exams",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exam_papers",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    data = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_papers", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_questions_chapter",
                table: "questions",
                sql: "is_answer_sheet OR chapter_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_exams_paper_id",
                table: "exams",
                column: "paper_id");

            migrationBuilder.AddForeignKey(
                name: "fk_exams_exam_papers_paper_id",
                table: "exams",
                column: "paper_id",
                principalTable: "exam_papers",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_exams_exam_papers_paper_id",
                table: "exams");

            migrationBuilder.DropTable(
                name: "exam_papers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_questions_chapter",
                table: "questions");

            migrationBuilder.DropIndex(
                name: "ix_exams_paper_id",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "is_answer_sheet",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "paper_id",
                table: "exams");

            migrationBuilder.AlterColumn<int>(
                name: "chapter_id",
                table: "questions",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
