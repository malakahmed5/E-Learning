using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ELearningHub.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AssistantExamsPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Module 5 adds the "Exams" permission (64). Assistants who could do everything (63) can still do
            // everything; assistants the teacher had limited stay limited.
            migrationBuilder.Sql("UPDATE memberships SET assistant_permissions = 127 WHERE assistant_permissions = 63;");
            migrationBuilder.AlterColumn<int>(
                name: "assistant_permissions",
                table: "memberships",
                type: "integer",
                nullable: false,
                defaultValue: 127,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 63);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "assistant_permissions",
                table: "memberships",
                type: "integer",
                nullable: false,
                defaultValue: 63,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 127);
            migrationBuilder.Sql("UPDATE memberships SET assistant_permissions = assistant_permissions & 63;");
        }
    }
}
