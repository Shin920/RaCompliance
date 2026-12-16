using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RaCompliance.Web.Migrations
{
    /// <inheritdoc />
    public partial class UniqueMaterialCodeAndCasNo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Materials_Code",
                table: "Materials");

            migrationBuilder.DropIndex(
                name: "IX_Ingredients_CasNo",
                table: "Ingredients");

            migrationBuilder.CreateIndex(
                name: "IX_Materials_Code",
                table: "Materials",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ingredients_CasNo",
                table: "Ingredients",
                column: "CasNo",
                unique: true,
                filter: "[CasNo] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Materials_Code",
                table: "Materials");

            migrationBuilder.DropIndex(
                name: "IX_Ingredients_CasNo",
                table: "Ingredients");

            migrationBuilder.CreateIndex(
                name: "IX_Materials_Code",
                table: "Materials",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_Ingredients_CasNo",
                table: "Ingredients",
                column: "CasNo");
        }
    }
}
