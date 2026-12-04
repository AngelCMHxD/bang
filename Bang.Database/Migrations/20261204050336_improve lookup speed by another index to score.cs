using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261204050336_improvelookupspeedbyanotherindextoscore : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Scores_BeatmapId_RulesetId_ModsAcronyms",
            table: "Scores",
            columns: new[] { "BeatmapId", "RulesetId", "ModsAcronyms" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Scores_BeatmapId_RulesetId_ModsAcronyms",
            table: "Scores");
    }
}
