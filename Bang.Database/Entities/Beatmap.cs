namespace Bang.Database.Entities;

public class Beatmap
{
    // https://osu.ppy.sh/docs/#beatmap
    public int BeatmapsetId { get; set; }
    public float DifficultyRating { get; set; }
    public int Id { get; set; }
    public int Mode { get; set; }
    public int Status { get; set; }
    public int TotalLength { get; set; }
    public int UserId { get; set; }
    public string Version { get; set; } = string.Empty;
    public string? Checksum { get; set; }
    public int[]? ExitTimes { get; set; }
    public int[]? FailTimes { get; set; }
    public int? MaxCombo { get; set; }
    
    // https://osu.ppy.sh/docs/#beatmapextended
    public float Accuracy { get; set; }
    public float Ar { get; set; }
    public float? Bpm { get; set; }
    public bool Convert { get; set; }
    public int CountCircles { get; set; }
    public int CountSliders { get; set; }
    public int CountSpinners { get; set; }
    public float Cs { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public float Drain { get; set; }
    public int HitLength { get; set; }
    public bool IsScoreable { get; set; }
    public DateTimeOffset? LastUpdated { get; set; }
    public int PassCount { get; set; }
    public int PlayCount { get; set; }
    public string Url { get; set; } = string.Empty;
    
    public BeatmapSet Beatmapset { get; set; } = null!;
}