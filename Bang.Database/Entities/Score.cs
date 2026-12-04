namespace Bang.Database.Entities;

public class Score
{
	public long Id { get; set; }
	public int UserId { get; set; }
	public int BeatmapId { get; set; }
	public int RulesetId { get; set; }

	public long TotalScore { get; set; }
	public long? LegacyScore { get; set; }
	public double Accuracy { get; set; }
	public int MaxCombo { get; set; }
	public string Rank { get; set; } = string.Empty;
	public bool Passed { get; set; }
	public double? PP { get; set; }
	public bool HasReplay { get; set; }

	public string ModsJson { get; set; } = "[]";
	public string[] ModsAcronyms { get; set; } = [];
	public bool IsRanked { get; set; }

	public string StatisticsJson { get; set; } = "{}";
	public string MaximumStatisticsJson { get; set; } = "{}";

	public DateTimeOffset? StartedAt { get; set; }
	public DateTimeOffset EndedAt { get; set; } = DateTimeOffset.UtcNow;

	public User User { get; set; } = null!;
	public Beatmap Beatmap { get; set; } = null!;
}
