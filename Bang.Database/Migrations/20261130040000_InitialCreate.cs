using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261130040000_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Username = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: true),
                OfficialOsuId = table.Column<int>(type: "integer", nullable: true),
                CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                AvatarUrl = table.Column<string>(type: "text", nullable: true),
                IsBot = table.Column<bool>(type: "boolean", nullable: false),
                IsRestricted = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OAuthTokens",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                AccessToken = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                RefreshToken = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Scopes = table.Column<string>(type: "text", nullable: false),
                UserId = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OAuthTokens", x => x.Id);
                table.ForeignKey(
                    name: "FK_OAuthTokens_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserStatistics",
            columns: table => new
            {
                UserId = table.Column<int>(type: "integer", nullable: false),
                RulesetId = table.Column<int>(type: "integer", nullable: false),
                LevelCurrent = table.Column<int>(type: "integer", nullable: false),
                LevelProgress = table.Column<int>(type: "integer", nullable: false),
                PP = table.Column<double>(type: "double precision", nullable: false),
                GlobalRank = table.Column<int>(type: "integer", nullable: true),
                CountryRank = table.Column<int>(type: "integer", nullable: true),
                RankedScore = table.Column<long>(type: "bigint", nullable: false),
                Accuracy = table.Column<double>(type: "double precision", nullable: false),
                PlayCount = table.Column<int>(type: "integer", nullable: false),
                TotalScore = table.Column<long>(type: "bigint", nullable: false),
                TotalHits = table.Column<long>(type: "bigint", nullable: false),
                MaxCombo = table.Column<int>(type: "integer", nullable: false),
                SSCount = table.Column<int>(type: "integer", nullable: false),
                SSPlusCount = table.Column<int>(type: "integer", nullable: false),
                SCount = table.Column<int>(type: "integer", nullable: false),
                SPlusCount = table.Column<int>(type: "integer", nullable: false),
                ACount = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserStatistics", x => new { x.UserId, x.RulesetId });
                table.ForeignKey(
                    name: "FK_UserStatistics_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OAuthTokens_AccessToken",
            table: "OAuthTokens",
            column: "AccessToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OAuthTokens_RefreshToken",
            table: "OAuthTokens",
            column: "RefreshToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OAuthTokens_UserId",
            table: "OAuthTokens",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Users_OfficialOsuId",
            table: "Users",
            column: "OfficialOsuId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_Username",
            table: "Users",
            column: "Username",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "OAuthTokens");

        migrationBuilder.DropTable(
            name: "UserStatistics");

        migrationBuilder.DropTable(
            name: "Users");
    }
}
