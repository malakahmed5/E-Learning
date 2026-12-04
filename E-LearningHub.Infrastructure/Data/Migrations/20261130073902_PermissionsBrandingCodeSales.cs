using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ELearningHub.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PermissionsBrandingCodeSales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "bio",
                table: "tenants",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "custom_domain",
                table: "tenants",
                type: "character varying(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "photo_url",
                table: "tenants",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subject",
                table: "tenants",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "assistant_permissions",
                table: "memberships",
                type: "integer",
                nullable: false,
                defaultValue: 63);

            migrationBuilder.AddColumn<DateTime>(
                name: "handed_out_at",
                table: "codes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "handed_out_note",
                table: "codes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "assigned_tenant_id",
                table: "code_batches",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tenant_images",
                columns: table => new
                {
                    tenant_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    content_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    data = table.Column<byte[]>(type: "bytea", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_images", x => new { x.tenant_id, x.kind });
                    table.ForeignKey(
                        name: "fk_tenant_images_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tenants_custom_domain",
                table: "tenants",
                column: "custom_domain",
                unique: true,
                filter: "custom_domain IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_code_batches_assigned_tenant_id",
                table: "code_batches",
                column: "assigned_tenant_id");

            migrationBuilder.AddForeignKey(
                name: "fk_code_batches_tenants_assigned_tenant_id",
                table: "code_batches",
                column: "assigned_tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_code_batches_tenants_assigned_tenant_id",
                table: "code_batches");

            migrationBuilder.DropTable(
                name: "tenant_images");

            migrationBuilder.DropIndex(
                name: "ix_tenants_custom_domain",
                table: "tenants");

            migrationBuilder.DropIndex(
                name: "ix_code_batches_assigned_tenant_id",
                table: "code_batches");

            migrationBuilder.DropColumn(
                name: "bio",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "custom_domain",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "photo_url",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "subject",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "assistant_permissions",
                table: "memberships");

            migrationBuilder.DropColumn(
                name: "handed_out_at",
                table: "codes");

            migrationBuilder.DropColumn(
                name: "handed_out_note",
                table: "codes");

            migrationBuilder.DropColumn(
                name: "assigned_tenant_id",
                table: "code_batches");
        }
    }
}
