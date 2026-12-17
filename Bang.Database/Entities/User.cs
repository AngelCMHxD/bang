namespace Bang.Database.Entities;

public class User
{
	public int Id { get; set; }
	public string Email { get; set; } = string.Empty;
	public string Username { get; set; } = string.Empty;
	public string? PasswordHash { get; set; }

	public int? OfficialOsuId { get; set; } // in case the user wants to link it...?

	public string CountryCode { get; set; } = "XX";
	public string? AvatarUrl { get; set; }

	public bool IsBot { get; set; }
	public bool IsRestricted { get; set; }
	public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

	public int DailyChallengeCurrentDailyStreak { get; set; }
	public int DailyChallengeCurrentWeeklyStreak { get; set; }
	public int DailyChallengeBestDailyStreak { get; set; }
	public int DailyChallengeBestWeeklyStreak { get; set; }
	public int DailyChallengePlaycount { get; set; }
	public DateTimeOffset? DailyChallengeLastUpdate { get; set; }
	public int DailyChallengeTop10PercentCount { get; set; }
	public int DailyChallengeTop50PercentCount { get; set; }
	public DateTimeOffset? DailyChallengeLastWeeklyStreak { get; set; }

	public List<UserStatistic> Statistics { get; set; } = [];
	public List<OAuthToken> Tokens { get; set; } = [];
}
