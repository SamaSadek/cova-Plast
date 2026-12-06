using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PreviewOrderTotals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "OrderTotalValid",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "LineTotalValid",
                table: "OrderItems");

            migrationBuilder.AddCheckConstraint(
                name: "OrderTotalValid",
                table: "Orders",
                sql: " \"Subtotal\" >= 0 AND \"Shipping\" >= 0 AND \"Total\" = \"Subtotal\" + \"Shipping\" AND \"Currency\" = 'EGP' ");

            migrationBuilder.AddCheckConstraint(
                name: "LineTotalValid",
                table: "OrderItems",
                sql: " \"Quantity\" BETWEEN 1 AND 99 AND \"UnitPrice\" >= 0 AND \"LineTotal\" = \"UnitPrice\" * \"Quantity\" ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "OrderTotalValid",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "LineTotalValid",
                table: "OrderItems");

            migrationBuilder.AddCheckConstraint(
                name: "OrderTotalValid",
                table: "Orders",
                sql: " \"Subtotal\" > 0 AND \"Shipping\" >= 0 AND \"Total\" = \"Subtotal\" + \"Shipping\" AND \"Currency\" = 'EGP' ");

            migrationBuilder.AddCheckConstraint(
                name: "LineTotalValid",
                table: "OrderItems",
                sql: " \"Quantity\" BETWEEN 1 AND 99 AND \"UnitPrice\" > 0 AND \"LineTotal\" = \"UnitPrice\" * \"Quantity\" ");
        }
    }
}
