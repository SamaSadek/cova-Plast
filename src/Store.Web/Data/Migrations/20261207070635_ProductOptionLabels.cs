using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Store.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProductOptionLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ArabicOptionName",
                table: "ProductVariants",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OptionName",
                table: "ProductVariants",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ArabicOptionName",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "OptionName",
                table: "ProductVariants");
        }
    }
}
