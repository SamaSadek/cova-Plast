using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Store.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConfirmedCommerce : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "PriceValid",
                table: "ProductVariants");

            migrationBuilder.AddColumn<long>(
                name: "CashCollectedAmount",
                table: "Orders",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CashCollectedAt",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CashCollectorId",
                table: "Orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CashReference",
                table: "Orders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Orders",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "UsesDispatchAllocation",
                table: "Orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ContentRevisions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Published = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: true),
                    AboutEnglish = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    AboutArabic = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    PublicEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    ContactsEnglish = table.Column<string>(type: "character varying(1600)", maxLength: 1600, nullable: true),
                    ContactsArabic = table.Column<string>(type: "character varying(1600)", maxLength: 1600, nullable: true),
                    EmailPlaceholderEnglish = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    EmailPlaceholderArabic = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ContactsPlaceholderEnglish = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ContactsPlaceholderArabic = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentRevisions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NationwideDelivery",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Fee = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NationwideDelivery", x => x.Id);
                    table.CheckConstraint("NationwideDeliveryValid", " \"Id\" = 1 AND \"Fee\" BETWEEN 0 AND 1000000000 ");
                });

            migrationBuilder.InsertData(
                table: "ContentRevisions",
                columns: new[] { "Id", "AboutArabic", "AboutEnglish", "ActorId", "ContactsArabic", "ContactsEnglish", "ContactsPlaceholderArabic", "ContactsPlaceholderEnglish", "CreatedAt", "EmailPlaceholderArabic", "EmailPlaceholderEnglish", "PublicEmail", "Published" },
                values: new object[] { -1L, "كوفا بتعمل ترابيزات وكراسي من البلاستيك المُشكّل. لاين، أول مجموعة من كوفا، تصميمها مستوحى من الخطوط المتداخلة.", "Cova makes molded plastic tables and chairs. Lyne, our first collection, takes its shape from interchanging lines.", null, null, null, "بيانات التواصل هتتضاف قريب", "Contact details coming soon", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "البريد الإلكتروني هيتضاف قريب", "Email coming soon", null, true });

            migrationBuilder.InsertData(
                table: "NationwideDelivery",
                columns: new[] { "Id", "Fee" },
                values: new object[] { 1, 10000L });

            migrationBuilder.AddCheckConstraint(
                name: "PriceValid",
                table: "ProductVariants",
                sql: " \"Price\" BETWEEN 0 AND 1000000000 ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContentRevisions");

            migrationBuilder.DropTable(
                name: "NationwideDelivery");

            migrationBuilder.DropCheckConstraint(
                name: "PriceValid",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "CashCollectedAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CashCollectedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CashCollectorId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CashReference",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "UsesDispatchAllocation",
                table: "Orders");

            migrationBuilder.AddCheckConstraint(
                name: "PriceValid",
                table: "ProductVariants",
                sql: " \"Price\" BETWEEN 1 AND 1000000000 ");
        }
    }
}
