using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261201001412_maketotalscorealonginsteadofint : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<long>(
            name: "TotalScore",
            table: "Scores",
            type: "bigint",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "TotalScore",
            table: "Scores",
            type: "integer",
            nullable: false,
            oldClrType: typeof(long),
            oldType: "bigint");
    }
}
