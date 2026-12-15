using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261215002344_addrecentactivity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RecentActivities",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<int>(type: "integer", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                BeatmapId = table.Column<int>(type: "integer", nullable: true),
                RulesetId = table.Column<int>(type: "integer", nullable: true),
                Rank = table.Column<int>(type: "integer", nullable: true),
                ScoreRank = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecentActivities", x => x.Id);
                table.ForeignKey(
                    name: "FK_RecentActivities_Beatmaps_BeatmapId",
                    column: x => x.BeatmapId,
                    principalTable: "Beatmaps",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_RecentActivities_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_RecentActivities_BeatmapId",
            table: "RecentActivities",
            column: "BeatmapId");

        migrationBuilder.CreateIndex(
            name: "IX_RecentActivities_UserId_CreatedAt",
            table: "RecentActivities",
            columns: new[] { "UserId", "CreatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "RecentActivities");
    }
}
