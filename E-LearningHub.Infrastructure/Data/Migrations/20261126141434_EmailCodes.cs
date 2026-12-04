using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ELearningHub.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EmailCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "two_factor_last_step",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "two_factor_secret",
                table: "accounts");

            migrationBuilder.RenameColumn(
                name: "two_factor_confirmed_at",
                table: "accounts",
                newName: "login_code_expires_at");

            // The old column held "two-factor confirmed at" dates, not code expiry times.
            migrationBuilder.Sql("UPDATE accounts SET login_code_expires_at = NULL;");

            migrationBuilder.AddColumn<string>(
                name: "email",
                table: "accounts",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "last_code_email_at",
                table: "accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "login_code_hash",
                table: "accounts",
                type: "character(64)",
                fixedLength: true,
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "email",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "last_code_email_at",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "login_code_hash",
                table: "accounts");

            migrationBuilder.RenameColumn(
                name: "login_code_expires_at",
                table: "accounts",
                newName: "two_factor_confirmed_at");

            migrationBuilder.AddColumn<long>(
                name: "two_factor_last_step",
                table: "accounts",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "two_factor_secret",
                table: "accounts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }
    }
}
