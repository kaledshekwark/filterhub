using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilterHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TuneProductList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductImages_ProductId",
                table: "ProductImages");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CreatedAt_Id",
                table: "Products",
                columns: new[] { "CreatedAt", "Id" },
                descending: new bool[0],
                filter: "[IsActive] = 1")
                .Annotation("SqlServer:Include", new[] { "CategoryId", "NameAr", "NameEn", "Slug", "Price", "OfferPrice", "OfferEndsAt", "Stock" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductImages_ProductId_SortOrder",
                table: "ProductImages",
                columns: new[] { "ProductId", "SortOrder" })
                .Annotation("SqlServer:Include", new[] { "Url", "Width", "Height" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_CreatedAt_Id",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductImages_ProductId_SortOrder",
                table: "ProductImages");

            migrationBuilder.CreateIndex(
                name: "IX_ProductImages_ProductId",
                table: "ProductImages",
                column: "ProductId");
        }
    }
}
