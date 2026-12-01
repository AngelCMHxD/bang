using System.Text.Json;
using System.Text.Json.Serialization;
using Bang.Database.Entities;

namespace Bang.Web.Mapping.BanchoAPI;

public class SubmitSoloScoreRequest
{
    public string Rank { get; set; } = "F";
    public long TotalScore { get; set; }
    public double Accuracy { get; set; }
    public int MaxCombo { get; set; }
    public bool Passed { get; set; }
    public int RulesetId { get; set; }
    public JsonElement Mods { get; set; }
    public JsonElement Statistics { get; set; }
    public JsonElement MaximumStatistics { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset EndedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class BanchoScore
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public int BeatmapId { get; set; }
    public int RulesetId { get; set; }
    public long TotalScore { get; set; }
    public double Accuracy { get; set; }
    public int MaxCombo { get; set; }
    public string Rank { get; set; } = string.Empty;
    public bool Passed { get; set; }
    [JsonPropertyName("pp")]
    public double? PP { get; set; }
    public bool HasReplay { get; set; }
    public string Type { get; set; } = "solo_score";
    public bool Ranked { get; set; } = true;
    public bool Preserve { get; set; } = true;
    public bool Processed { get; set; } = true;

    public JsonElement Mods { get; set; }
    public JsonElement Statistics { get; set; }
    public JsonElement MaximumStatistics { get; set; }

    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset EndedAt { get; set; }

    public BanchoScoreUser? User { get; set; }

    public static BanchoScore FromEntity(Score score)
    {
        using var modsDoc = JsonDocument.Parse(score.ModsJson);
        using var statsDoc = JsonDocument.Parse(score.StatisticsJson);
        using var maxStatsDoc = JsonDocument.Parse(score.MaximumStatisticsJson);

        return new BanchoScore
        {
            Id = score.Id,
            UserId = score.UserId,
            BeatmapId = score.BeatmapId,
            RulesetId = score.RulesetId,
            TotalScore = score.TotalScore,
            Accuracy = score.Accuracy,
            MaxCombo = score.MaxCombo,
            Rank = score.Rank,
            Passed = score.Passed,
            PP = score.PP,
            HasReplay = score.HasReplay,
            StartedAt = score.StartedAt,
            EndedAt = score.EndedAt,
            Mods = modsDoc.RootElement.Clone(),
            Statistics = statsDoc.RootElement.Clone(),
            MaximumStatistics = maxStatsDoc.RootElement.Clone(),
            User = score.User is null ? null : new BanchoScoreUser
            {
                Id = score.User.Id,
                Username = score.User.Username,
                CountryCode = score.User.CountryCode,
                AvatarUrl = $"https://a.ppy.sh/{score.User.Id}"
            }
        };
    }
}

public class BanchoScoreUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "XX";
    public string AvatarUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool IsOnline { get; set; } = true;
}

public class BanchoUserBeatmapScore
{
    public int Position { get; set; }
    public BanchoScore Score { get; set; } = null!;
}

public class BanchoBeatmapScores
{
    public List<BanchoScore> Scores { get; set; } = [];

    [JsonPropertyName("userScore")]
    public BanchoUserBeatmapScore? UserScore { get; set; }
}