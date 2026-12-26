using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KisiselFinans.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixBudgetLimitUserIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BudgetLimits_CategoryId_Year_Month",
                table: "BudgetLimits");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLimits_CategoryId",
                table: "BudgetLimits",
                column: "CategoryId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BudgetLimits_CategoryId",
                table: "BudgetLimits");

            migrationBuilder.CreateIndex(
                name: "IX_BudgetLimits_CategoryId_Year_Month",
                table: "BudgetLimits",
                columns: new[] { "CategoryId", "Year", "Month" },
                unique: true);
        }
    }
}
