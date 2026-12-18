using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Siteteskop.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccruals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "accruals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    site_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    period_year = table.Column<int>(type: "integer", nullable: true),
                    period_month = table.Column<int>(type: "integer", nullable: true),
                    accrual_date = table.Column<DateOnly>(type: "date", nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    method = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    basis = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    input_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    unit_count = table.Column<int>(type: "integer", nullable: false),
                    unit_types = table.Column<List<string>>(type: "text[]", nullable: false),
                    block_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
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
                    table.PrimaryKey("pk_accruals", x => x.id);
                    table.ForeignKey(
                        name: "fk_accruals_accruals_reversal_of_id",
                        column: x => x.reversal_of_id,
                        principalTable: "accruals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "accrual_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    site_id = table.Column<Guid>(type: "uuid", nullable: false),
                    accrual_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    weight = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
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
                    table.PrimaryKey("pk_accrual_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_accrual_lines_accruals_accrual_id",
                        column: x => x.accrual_id,
                        principalTable: "accruals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_accrual_lines_accrual_id_unit_id",
                table: "accrual_lines",
                columns: new[] { "accrual_id", "unit_id" },
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_accrual_lines_site_id_unit_id",
                table: "accrual_lines",
                columns: new[] { "site_id", "unit_id" });

            migrationBuilder.CreateIndex(
                name: "ix_accruals_reversal_of_id",
                table: "accruals",
                column: "reversal_of_id",
                unique: true,
                filter: "reversal_of_id IS NOT NULL AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_accruals_site_id_period_year_period_month",
                table: "accruals",
                columns: new[] { "site_id", "period_year", "period_month" });

            // Modüller arası FK'lar (EF modeli bilmez; Sites ↔ Dues bağımlılığı yaratmamak için yalnızca veritabanında).
            migrationBuilder.AddForeignKey(
                name: "fk_accrual_lines_units_unit_id",
                table: "accrual_lines", column: "unit_id",
                principalTable: "units", principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(
                name: "fk_accrual_lines_sites_site_id",
                table: "accrual_lines", column: "site_id",
                principalTable: "sites", principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(
                name: "fk_accruals_sites_site_id",
                table: "accruals", column: "site_id",
                principalTable: "sites", principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "accrual_lines");

            migrationBuilder.DropTable(
                name: "accruals");
        }
    }
}
