using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261207045042_adduuidtomessages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Uuid",
            table: "ChatMessages",
            type: "text",
            nullable: false,
            defaultValue: "");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Uuid",
            table: "ChatMessages");
    }
}
