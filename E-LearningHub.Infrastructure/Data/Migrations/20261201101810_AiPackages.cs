using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ELearningHub.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AiPackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_plans",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    questions_per_month = table.Column<int>(type: "integer", nullable: false),
                    gradings_per_month = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_plans", x => x.id);
                    table.CheckConstraint("ck_ai_plans_amounts", "questions_per_month >= 0 AND gradings_per_month >= 0");
                    table.CheckConstraint("ck_ai_plans_price", "price >= 0");
                });

            migrationBuilder.CreateTable(
                name: "ai_subscriptions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<int>(type: "integer", nullable: false),
                    plan_id = table.Column<int>(type: "integer", nullable: true),
                    plan_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    questions_limit = table.Column<int>(type: "integer", nullable: false),
                    gradings_limit = table.Column<int>(type: "integer", nullable: false),
                    questions_used = table.Column<int>(type: "integer", nullable: false),
                    gradings_used = table.Column<int>(type: "integer", nullable: false),
                    starts_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    source = table.Column<int>(type: "integer", nullable: false),
                    activated_by_account_id = table.Column<int>(type: "integer", nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ended_early_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_subscriptions", x => x.id);
                    table.CheckConstraint("ck_ai_subscriptions_gradings", "gradings_used >= 0 AND gradings_used <= gradings_limit");
                    table.CheckConstraint("ck_ai_subscriptions_period", "ends_at > starts_at");
                    table.CheckConstraint("ck_ai_subscriptions_questions", "questions_used >= 0 AND questions_used <= questions_limit");
                    table.ForeignKey(
                        name: "fk_ai_subscriptions_accounts_activated_by_account_id",
                        column: x => x.activated_by_account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ai_subscriptions_ai_plans_plan_id",
                        column: x => x.plan_id,
                        principalTable: "ai_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_ai_subscriptions_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ai_usages",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    subscription_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_id = table.Column<int>(type: "integer", nullable: false),
                    account_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    units = table.Column<int>(type: "integer", nullable: false),
                    refunded = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_usages", x => x.id);
                    table.CheckConstraint("ck_ai_usages_units", "units > 0");
                    table.ForeignKey(
                        name: "fk_ai_usages_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ai_usages_ai_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalTable: "ai_subscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_subscriptions_activated_by_account_id",
                table: "ai_subscriptions",
                column: "activated_by_account_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_subscriptions_plan_id",
                table: "ai_subscriptions",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_subscriptions_tenant_id_ends_at",
                table: "ai_subscriptions",
                columns: new[] { "tenant_id", "ends_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ai_usages_account_id",
                table: "ai_usages",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_usages_subscription_id",
                table: "ai_usages",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_usages_tenant_id_created_at",
                table: "ai_usages",
                columns: new[] { "tenant_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_usages");

            migrationBuilder.DropTable(
                name: "ai_subscriptions");

            migrationBuilder.DropTable(
                name: "ai_plans");
        }
    }
}
