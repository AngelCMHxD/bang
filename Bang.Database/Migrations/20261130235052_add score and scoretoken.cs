using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261130235052_addscoreandscoretoken : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Scores",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<int>(type: "integer", nullable: false),
                BeatmapId = table.Column<int>(type: "integer", nullable: false),
                RulesetId = table.Column<int>(type: "integer", nullable: false),
                TotalScore = table.Column<int>(type: "integer", nullable: false),
                Accuracy = table.Column<double>(type: "double precision", nullable: false),
                MaxCombo = table.Column<int>(type: "integer", nullable: false),
                Rank = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                Passed = table.Column<bool>(type: "boolean", nullable: false),
                PP = table.Column<double>(type: "double precision", nullable: true),
                HasReplay = table.Column<bool>(type: "boolean", nullable: false),
                ModsJson = table.Column<string>(type: "jsonb", nullable: false),
                StatisticsJson = table.Column<string>(type: "jsonb", nullable: false),
                MaximumStatisticsJson = table.Column<string>(type: "jsonb", nullable: false),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Scores", x => x.Id);
                table.ForeignKey(
                    name: "FK_Scores_Beatmaps_BeatmapId",
                    column: x => x.BeatmapId,
                    principalTable: "Beatmaps",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Scores_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ScoreTokens",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<int>(type: "integer", nullable: false),
                BeatmapId = table.Column<int>(type: "integer", nullable: false),
                RulesetId = table.Column<int>(type: "integer", nullable: false),
                BeatmapHash = table.Column<string>(type: "text", nullable: true),
                VersionHash = table.Column<string>(type: "text", nullable: true),
                IsUsed = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScoreTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScoreTokens_Beatmaps_BeatmapId",
                    column: x => x.BeatmapId,
                    principalTable: "Beatmaps",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ScoreTokens_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Scores_BeatmapId_RulesetId_Passed_TotalScore",
            table: "Scores",
            columns: new[] { "BeatmapId", "RulesetId", "Passed", "TotalScore" });

        migrationBuilder.CreateIndex(
            name: "IX_Scores_UserId",
            table: "Scores",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_ScoreTokens_BeatmapId",
            table: "ScoreTokens",
            column: "BeatmapId");

        migrationBuilder.CreateIndex(
            name: "IX_ScoreTokens_UserId_BeatmapId",
            table: "ScoreTokens",
            columns: new[] { "UserId", "BeatmapId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Scores");

        migrationBuilder.DropTable(
            name: "ScoreTokens");
    }
}
