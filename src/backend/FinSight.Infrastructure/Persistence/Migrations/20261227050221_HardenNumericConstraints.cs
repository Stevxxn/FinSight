using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinSight.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenNumericConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_transfers_finite_amounts",
                table: "transfers",
                sql: "amount <> 'NaN'::numeric");

            migrationBuilder.AddCheckConstraint(
                name: "ck_transactions_finite_amounts",
                table: "transactions",
                sql: "amount <> 'NaN'::numeric");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invoices_finite_amounts",
                table: "invoices",
                sql: "subtotal <> 'NaN'::numeric\nAND discount_total <> 'NaN'::numeric\nAND tax_total <> 'NaN'::numeric\nAND total <> 'NaN'::numeric");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invoice_items_finite_amounts",
                table: "invoice_items",
                sql: "quantity <> 'NaN'::numeric\nAND unit_price <> 'NaN'::numeric\nAND discount <> 'NaN'::numeric\nAND tax_amount <> 'NaN'::numeric\nAND subtotal <> 'NaN'::numeric\nAND total <> 'NaN'::numeric");

            migrationBuilder.AddCheckConstraint(
                name: "ck_budgets_finite_amounts",
                table: "budgets",
                sql: "amount <> 'NaN'::numeric");

            migrationBuilder.AddCheckConstraint(
                name: "ck_accounts_finite_amounts",
                table: "accounts",
                sql: "opening_balance <> 'NaN'::numeric");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_transfers_finite_amounts",
                table: "transfers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_transactions_finite_amounts",
                table: "transactions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_invoices_finite_amounts",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "ck_invoice_items_finite_amounts",
                table: "invoice_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_budgets_finite_amounts",
                table: "budgets");

            migrationBuilder.DropCheckConstraint(
                name: "ck_accounts_finite_amounts",
                table: "accounts");
        }
    }
}
