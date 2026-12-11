using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261211075534_addUserFavouriteBeatmapSet : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UserFavouriteBeatmapSets",
            columns: table => new
            {
                UserId = table.Column<int>(type: "integer", nullable: false),
                BeatmapSetId = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserFavouriteBeatmapSets", x => new { x.UserId, x.BeatmapSetId });
                table.ForeignKey(
                    name: "FK_UserFavouriteBeatmapSets_BeatmapSets_BeatmapSetId",
                    column: x => x.BeatmapSetId,
                    principalTable: "BeatmapSets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserFavouriteBeatmapSets_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UserFavouriteBeatmapSets_BeatmapSetId",
            table: "UserFavouriteBeatmapSets",
            column: "BeatmapSetId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UserFavouriteBeatmapSets");
    }
}
