using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bang.Database.Migrations;

/// <inheritdoc />
public partial class _20261217054118_adddailychallengepropertiestousers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DailyChallengeBestDailyStreak",
            table: "Users",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "DailyChallengeBestWeeklyStreak",
            table: "Users",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "DailyChallengeCurrentDailyStreak",
            table: "Users",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "DailyChallengeCurrentWeeklyStreak",
            table: "Users",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DailyChallengeLastUpdate",
            table: "Users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DailyChallengeLastWeeklyStreak",
            table: "Users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "DailyChallengePlaycount",
            table: "Users",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DailyChallengeBestDailyStreak",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DailyChallengeBestWeeklyStreak",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DailyChallengeCurrentDailyStreak",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DailyChallengeCurrentWeeklyStreak",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DailyChallengeLastUpdate",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DailyChallengeLastWeeklyStreak",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "DailyChallengePlaycount",
            table: "Users");
    }
}
