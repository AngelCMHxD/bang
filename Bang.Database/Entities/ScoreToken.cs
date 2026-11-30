namespace Bang.Database.Entities;

public class ScoreToken
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public int BeatmapId { get; set; }
    public int RulesetId { get; set; }
    
    public string? BeatmapHash { get; set; }
    public string? VersionHash { get; set; }
    public bool IsUsed { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    
    public User User { get; set; } = null!;
    public Beatmap Beatmap { get; set; } = null!;
}