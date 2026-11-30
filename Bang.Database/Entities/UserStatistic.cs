namespace Bang.Database.Entities;

public class UserStatistic
{
    public int UserId { get; set; }
    public int RulesetId { get; set; }

    public int LevelCurrent { get; set; } = 1;
    public int LevelProgress { get; set; }
    public double PP { get; set; }
    public int? GlobalRank { get; set; }
    public int? CountryRank { get; set; }
    public long RankedScore { get; set; }
    public double Accuracy { get; set; } = 100.0;
    public int PlayCount { get; set; }
    public long TotalScore { get; set; }
    public long TotalHits { get; set; }
    public int MaxCombo { get; set; }
    public int SSCount { get; set; }
    public int SSPlusCount { get; set; }
    public int SCount { get; set; }
    public int SPlusCount { get; set; }
    public int ACount { get; set; }

    public User User { get; set; } = null!;
}