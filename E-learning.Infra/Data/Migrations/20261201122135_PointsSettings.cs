using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ELearning.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PointsSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "attendance_points",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "exam_mark_points",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "follow_up_absences_in_a_row",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "follow_up_grade_percent",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 50);

            migrationBuilder.AddColumn<int>(
                name: "follow_up_missed_homeworks",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "homework_mark_points",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<int>(
                name: "homework_on_time_points",
                table: "teacher_settings",
                type: "integer",
                nullable: false,
                defaultValue: 2);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "attendance_points",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "exam_mark_points",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "follow_up_absences_in_a_row",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "follow_up_grade_percent",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "follow_up_missed_homeworks",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "homework_mark_points",
                table: "teacher_settings");

            migrationBuilder.DropColumn(
                name: "homework_on_time_points",
                table: "teacher_settings");
        }
    }
}
