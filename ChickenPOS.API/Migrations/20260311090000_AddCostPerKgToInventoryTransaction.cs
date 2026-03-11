using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChickenPOS.API.Migrations
{
    /// <inheritdoc />
    public partial class AddCostPerKgToInventoryTransaction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CostPerKg",
                table: "InventoryTransactions",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CostPerKg",
                table: "InventoryTransactions");
        }
    }
}
