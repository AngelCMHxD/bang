namespace Bang.Database.Entities;

public class RecentActivity
{
	public long Id { get; set; }
	public int UserId { get; set; }
	public string Type { get; set; } = string.Empty;
	public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
	public int? BeatmapId { get; set; }
	public int? RulesetId { get; set; }
	public int? Rank { get; set; }
	public string? ScoreRank { get; set; }

	public User User { get; set; } = null!;
	public Beatmap? Beatmap { get; set; }
}
