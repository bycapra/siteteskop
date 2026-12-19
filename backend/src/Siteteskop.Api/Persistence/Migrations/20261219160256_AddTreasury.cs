using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Siteteskop.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTreasury : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cash_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    site_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    bank_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    iban = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cash_accounts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cash_categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    site_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cash_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cash_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    site_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    counterparty = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    document_no = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    reversal_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reversal_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cash_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_cash_entries_cash_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "cash_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cash_entries_cash_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "cash_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cash_entries_cash_entries_reversal_of_id",
                        column: x => x.reversal_of_id,
                        principalTable: "cash_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cash_accounts_site_id_default",
                table: "cash_accounts",
                column: "site_id",
                unique: true,
                filter: "is_default = true AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_cash_accounts_site_id_name",
                table: "cash_accounts",
                columns: new[] { "site_id", "name" },
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_cash_categories_site_id_kind_name",
                table: "cash_categories",
                columns: new[] { "site_id", "kind", "name" },
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_cash_entries_account_id",
                table: "cash_entries",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_cash_entries_category_id",
                table: "cash_entries",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_cash_entries_reversal_of_id",
                table: "cash_entries",
                column: "reversal_of_id",
                unique: true,
                filter: "reversal_of_id IS NOT NULL AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_cash_entries_site_id_date",
                table: "cash_entries",
                columns: new[] { "site_id", "date" });

            // Mevcut tahsilatlar: tahsilatı olan her siteye varsayılan "Kasa" hesabı açılır ve tahsilatlar ona bağlanır.
            migrationBuilder.AddColumn<Guid>(
                name: "account_id", table: "payments", type: "uuid", nullable: true);
            migrationBuilder.Sql("""
                INSERT INTO cash_accounts (id, site_id, name, type, is_active, is_default, created_at, is_deleted)
                SELECT gen_random_uuid(), s.site_id, 'Kasa', 'Cash', true, true, now(), false
                FROM (SELECT DISTINCT site_id FROM payments) s;
                UPDATE payments p SET account_id = a.id
                FROM cash_accounts a WHERE a.site_id = p.site_id AND a.is_default AND NOT a.is_deleted;
                """);
            migrationBuilder.AlterColumn<Guid>(
                name: "account_id", table: "payments", type: "uuid", nullable: false,
                oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
            migrationBuilder.CreateIndex(
                name: "ix_payments_account_id", table: "payments", column: "account_id");

            // Modüller arası FK'lar (EF modeli bilmez; yalnızca veritabanında).
            migrationBuilder.AddForeignKey(
                name: "fk_payments_cash_accounts_account_id",
                table: "payments", column: "account_id",
                principalTable: "cash_accounts", principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
            foreach (var table in new[] { "cash_accounts", "cash_categories", "cash_entries" })
                migrationBuilder.AddForeignKey(
                    name: $"fk_{table}_sites_site_id",
                    table: table, column: "site_id",
                    principalTable: "sites", principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "fk_payments_cash_accounts_account_id", table: "payments");

            migrationBuilder.DropTable(
                name: "cash_entries");

            migrationBuilder.DropTable(
                name: "cash_accounts");

            migrationBuilder.DropTable(
                name: "cash_categories");

            migrationBuilder.DropIndex(
                name: "ix_payments_account_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "account_id",
                table: "payments");
        }
    }
}
