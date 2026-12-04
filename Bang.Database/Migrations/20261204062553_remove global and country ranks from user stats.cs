using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261204062553_removeglobalandcountryranksfromuserstats : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CountryRank",
            table: "UserStatistics");

        migrationBuilder.DropColumn(
            name: "GlobalRank",
            table: "UserStatistics");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "CountryRank",
            table: "UserStatistics",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "GlobalRank",
            table: "UserStatistics",
            type: "integer",
            nullable: true);
    }
}
