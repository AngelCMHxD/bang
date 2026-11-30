using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261130213108_addbeatmapsandbeatmapsets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "CountryCode",
            table: "Users",
            type: "character varying(7)",
            maxLength: 7,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(2)",
            oldMaxLength: 2);

        migrationBuilder.CreateTable(
            name: "BeatmapSets",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Artist = table.Column<string>(type: "text", nullable: false),
                ArtistUnicode = table.Column<string>(type: "text", nullable: true),
                Cover = table.Column<string>(type: "text", nullable: false),
                Cover2x = table.Column<string>(type: "text", nullable: false),
                Card = table.Column<string>(type: "text", nullable: false),
                Card2x = table.Column<string>(type: "text", nullable: false),
                List = table.Column<string>(type: "text", nullable: false),
                List2x = table.Column<string>(type: "text", nullable: false),
                Slimcover = table.Column<string>(type: "text", nullable: false),
                Slimcover2x = table.Column<string>(type: "text", nullable: false),
                Creator = table.Column<string>(type: "text", nullable: false),
                FavouriteCount = table.Column<int>(type: "integer", nullable: false),
                Nsfw = table.Column<bool>(type: "boolean", nullable: false),
                Offset = table.Column<int>(type: "integer", nullable: false),
                PlayCount = table.Column<int>(type: "integer", nullable: false),
                PreviewUrl = table.Column<string>(type: "text", nullable: false),
                Source = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Spotlight = table.Column<bool>(type: "boolean", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                TitleUnicode = table.Column<string>(type: "text", nullable: true),
                UserId = table.Column<int>(type: "integer", nullable: false),
                Video = table.Column<bool>(type: "boolean", nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                DownloadDisabled = table.Column<bool>(type: "boolean", nullable: false),
                MoreInformation = table.Column<string>(type: "text", nullable: true),
                Bpm = table.Column<float>(type: "real", nullable: true),
                CanBeHyped = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DiscussionLocked = table.Column<bool>(type: "boolean", nullable: false),
                HypeCurrent = table.Column<int>(type: "integer", nullable: true),
                HypeRequired = table.Column<int>(type: "integer", nullable: true),
                IsScoreable = table.Column<bool>(type: "boolean", nullable: false),
                LastUpdated = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LegacyThreadUrl = table.Column<string>(type: "text", nullable: true),
                NominationsCurrent = table.Column<int>(type: "integer", nullable: true),
                NominationsRequired = table.Column<int>(type: "integer", nullable: true),
                RankedDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Rating = table.Column<float>(type: "real", nullable: false),
                Storyboard = table.Column<bool>(type: "boolean", nullable: false),
                SubmittedDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Tags = table.Column<string>(type: "text", nullable: false),
                GenreId = table.Column<int>(type: "integer", nullable: true),
                LanguageId = table.Column<int>(type: "integer", nullable: true),
                TrackId = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BeatmapSets", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Beatmaps",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                BeatmapsetId = table.Column<int>(type: "integer", nullable: false),
                DifficultyRating = table.Column<float>(type: "real", nullable: false),
                Mode = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                TotalLength = table.Column<int>(type: "integer", nullable: false),
                UserId = table.Column<int>(type: "integer", nullable: false),
                Version = table.Column<string>(type: "text", nullable: false),
                Checksum = table.Column<string>(type: "text", nullable: true),
                ExitTimes = table.Column<int[]>(type: "integer[]", nullable: true),
                FailTimes = table.Column<int[]>(type: "integer[]", nullable: true),
                MaxCombo = table.Column<int>(type: "integer", nullable: true),
                Accuracy = table.Column<float>(type: "real", nullable: false),
                Ar = table.Column<float>(type: "real", nullable: false),
                Bpm = table.Column<float>(type: "real", nullable: true),
                Convert = table.Column<bool>(type: "boolean", nullable: false),
                CountCircles = table.Column<int>(type: "integer", nullable: false),
                CountSliders = table.Column<int>(type: "integer", nullable: false),
                CountSpinners = table.Column<int>(type: "integer", nullable: false),
                Cs = table.Column<float>(type: "real", nullable: false),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Drain = table.Column<float>(type: "real", nullable: false),
                HitLength = table.Column<int>(type: "integer", nullable: false),
                IsScoreable = table.Column<bool>(type: "boolean", nullable: false),
                LastUpdated = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                PassCount = table.Column<int>(type: "integer", nullable: false),
                PlayCount = table.Column<int>(type: "integer", nullable: false),
                Url = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Beatmaps", x => x.Id);
                table.ForeignKey(
                    name: "FK_Beatmaps_BeatmapSets_BeatmapsetId",
                    column: x => x.BeatmapsetId,
                    principalTable: "BeatmapSets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Beatmaps_BeatmapsetId",
            table: "Beatmaps",
            column: "BeatmapsetId");

        migrationBuilder.CreateIndex(
            name: "IX_Beatmaps_Checksum",
            table: "Beatmaps",
            column: "Checksum");

        migrationBuilder.CreateIndex(
            name: "IX_BeatmapSets_UserId",
            table: "BeatmapSets",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Beatmaps");

        migrationBuilder.DropTable(
            name: "BeatmapSets");

        migrationBuilder.AlterColumn<string>(
            name: "CountryCode",
            table: "Users",
            type: "character varying(2)",
            maxLength: 2,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(7)",
            oldMaxLength: 7);
    }
}
