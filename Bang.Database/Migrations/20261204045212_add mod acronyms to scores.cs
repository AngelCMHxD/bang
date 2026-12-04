using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261204045212_addmodacronymstoscores : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<long>(
            name: "LegacyScore",
            table: "Scores",
            type: "bigint",
            nullable: true,
            oldClrType: typeof(double),
            oldType: "double precision",
            oldNullable: true);

        migrationBuilder.AddColumn<string[]>(
            name: "ModsAcronyms",
            table: "Scores",
            type: "text[]",
            nullable: false,
            defaultValue: new string[0]);

        migrationBuilder.CreateIndex(
            name: "IX_Scores_ModsAcronyms",
            table: "Scores",
            column: "ModsAcronyms")
            .Annotation("Npgsql:IndexMethod", "gin");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Scores_ModsAcronyms",
            table: "Scores");

        migrationBuilder.DropColumn(
            name: "ModsAcronyms",
            table: "Scores");

        migrationBuilder.AlterColumn<double>(
            name: "LegacyScore",
            table: "Scores",
            type: "double precision",
            nullable: true,
            oldClrType: typeof(long),
            oldType: "bigint",
            oldNullable: true);
    }
}
