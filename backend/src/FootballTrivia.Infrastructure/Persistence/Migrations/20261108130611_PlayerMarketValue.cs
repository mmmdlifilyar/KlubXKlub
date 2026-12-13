using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FootballTrivia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlayerMarketValue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "MarketValue",
                table: "Players",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MarketValue",
                table: "Players");
        }
    }
}
