using System.Text.Json.Serialization;
using Bang.Database.Entities;

namespace Bang.Web.Mapping.BanchoAPI;

public class BanchoUser
{
	public int Id { get; set; }
	public string Username { get; set; } = string.Empty;
	public string CountryCode { get; set; } = "XX";
	public string AvatarUrl { get; set; } = string.Empty;
	public string CoverUrl { get; set; } = string.Empty;
	public bool IsActive { get; set; } = true;
	public DateTimeOffset? LastVisit { get; set; } = DateTimeOffset.UtcNow;
	public bool IsBot { get; set; }
	public bool IsDeleted { get; set; }
	public bool IsOnline { get; set; } = true;
	public bool IsSupporter { get; set; } = true;
	public int SupportLevel { get; set; } = 3;

	[JsonPropertyName("playmode")]
	public string PlayMode { get; set; } = "osu";

	public DateTimeOffset JoinDate { get; set; } = DateTimeOffset.UtcNow;
	public BanchoUserStatistics Statistics { get; set; } = new();

	public string[] ProfileOrder { get; set; } =
	["me", "recent_activity", "top_ranks", "medals", "historical", "beatmaps", "kudosu"];

	public object[] UserAchievements { get; set; } = [];
	public object[] MonthlyPlaycounts { get; set; } = [];
	public object[] ReplaysWatchedCounts { get; set; } = [];
	public object[] Badges { get; set; } = [];
	public object[] Groups { get; set; } = [];
	public object[] AccountHistory { get; set; } = [];
	public object[] ActiveTournamentBanners { get; set; } = [];
	public string[] PreviousUsernames { get; set; } = [];
	public BanchoKudosu Kudosu { get; set; } = new();
	public BanchoUserPage Page { get; set; } = new();
	public BanchoUserCover Cover { get; set; } = new();
	public int FavouriteBeatmapsetCount { get; set; }
	public int ScoresBestCount { get; set; }
	public int ScoresFirstCount { get; set; }
	public int ScoresRecentCount { get; set; }
	public int BeatmapPlaycountsCount { get; set; }
	public BanchoRankHistory? RankHistory { get; set; }
	public BanchoDailyChallengeUserStats DailyChallengeUserStats { get; set; } = new();

	public static int ParseRulesetId(string? ruleset) =>
		ruleset switch
		{
			"taiko" => 1,
			"fruits" => 2,
			"mania" => 3,
			_ => 0,
		};

	public static string GetRulesetShortName(int rulesetId) =>
		rulesetId switch
		{
			1 => "taiko",
			2 => "fruits",
			3 => "mania",
			_ => "osu",
		};

	public static BanchoUser FromEntity(
		User user,
		int rulesetId = 0,
		int? globalRank = null,
		int? countryRank = null,
		int favouriteBeatmapsetCount = 0,
		int scoresBestCount = 0,
		int scoresFirstCount = 0,
		int scoresRecentCount = 0,
		int beatmapPlaycountsCount = 0,
		int[]? rankHistory = null
	)
	{
		UserStatistic? stats = user.Statistics.FirstOrDefault(s => s.RulesetId == rulesetId);

		return new BanchoUser
		{
			Id = user.Id,
			Username = user.Username,
			CountryCode = string.IsNullOrWhiteSpace(user.CountryCode) ? "XX" : user.CountryCode,
			AvatarUrl = string.IsNullOrEmpty(user.AvatarUrl)
				? "http://localhost:5252/avatars/default.png"
				: user.AvatarUrl,
			IsBot = user.IsBot,
			PlayMode = GetRulesetShortName(rulesetId),
			JoinDate = user.CreatedAt,
			Statistics = stats is null
				? new BanchoUserStatistics()
				: BanchoUserStatistics.FromEntity(stats, globalRank, countryRank),
			FavouriteBeatmapsetCount = favouriteBeatmapsetCount,
			ScoresBestCount = scoresBestCount,
			ScoresFirstCount = scoresFirstCount,
			ScoresRecentCount = scoresRecentCount,
			BeatmapPlaycountsCount = beatmapPlaycountsCount,
			RankHistory = rankHistory is { Length: > 0 }
				? new BanchoRankHistory
				{
					Mode = GetRulesetShortName(rulesetId),
					Data = rankHistory,
				}
				: null,
			DailyChallengeUserStats = BanchoDailyChallengeUserStats.FromEntity(user),
		};
	}
}

public class BanchoDailyChallengeUserStats
{
	public int UserId { get; set; }
	public int DailyStreakBest { get; set; }
	public int DailyStreakCurrent { get; set; }
	public int WeeklyStreakBest { get; set; }
	public int WeeklyStreakCurrent { get; set; }

	[JsonPropertyName("top_10p_placements")]
	public int Top10pPlacements { get; set; }

	[JsonPropertyName("top_50p_placements")]
	public int Top50pPlacements { get; set; }

	public int Playcount { get; set; }
	public DateTimeOffset? LastUpdate { get; set; }
	public DateTimeOffset? LastWeeklyStreak { get; set; }

	public static BanchoDailyChallengeUserStats FromEntity(User user)
	{
		var today = DateOnly.FromDateTime(DateTime.UtcNow);
		bool dailyActive =
			user.DailyChallengeLastUpdate is { } lastUpdate
			&& DateOnly.FromDateTime(lastUpdate.UtcDateTime) >= today.AddDays(-1);

		return new BanchoDailyChallengeUserStats
		{
			UserId = user.Id,
			DailyStreakBest = user.DailyChallengeBestDailyStreak,
			DailyStreakCurrent = dailyActive ? user.DailyChallengeCurrentDailyStreak : 0,
			WeeklyStreakBest = user.DailyChallengeBestWeeklyStreak,
			WeeklyStreakCurrent = user.DailyChallengeCurrentWeeklyStreak,
			Top10pPlacements = user.DailyChallengeTop10PercentCount,
			Top50pPlacements = user.DailyChallengeTop50PercentCount,
			Playcount = user.DailyChallengePlaycount,
			LastUpdate = user.DailyChallengeLastUpdate,
			LastWeeklyStreak = user.DailyChallengeLastWeeklyStreak,
		};
	}
}

public class BanchoRankHistory
{
	public string Mode { get; set; } = string.Empty;
	public int[] Data { get; set; } = [];
}

public class BanchoUserStatistics
{
	public BanchoLevelInfo Level { get; set; } = new();

	[JsonPropertyName("pp")]
	public double PP { get; set; }

	public int? GlobalRank { get; set; }
	public int? CountryRank { get; set; }
	public long RankedScore { get; set; }

	[JsonPropertyName("hit_accuracy")]
	public double HitAccuracy { get; set; }

	public int PlayCount { get; set; }
	public int PlayTime { get; set; }
	public long TotalScore { get; set; }
	public long TotalHits { get; set; }

	[JsonPropertyName("maximum_combo")]
	public int MaximumCombo { get; set; }

	public int ReplaysWatchedByOthers { get; set; }
	public bool IsRanked { get; set; }

	[JsonPropertyName("grade_counts")]
	public BanchoGradeCounts GradeCounts { get; set; } = new();

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public BanchoUser? User { get; set; }

	public static BanchoUserStatistics FromEntity(
		UserStatistic stats,
		int? globalRank = null,
		int? countryRank = null,
		BanchoUser? user = null
	)
	{
		var (current, progress) = CalculateLevel(stats.TotalScore);

		return new BanchoUserStatistics
		{
			Level = new BanchoLevelInfo { Current = current, Progress = progress },
			PP = stats.PP,
			GlobalRank = globalRank,
			CountryRank = countryRank,
			RankedScore = stats.RankedScore,
			HitAccuracy = stats.Accuracy,
			PlayCount = stats.PlayCount,
			TotalScore = stats.TotalScore,
			TotalHits = stats.TotalHits,
			MaximumCombo = stats.MaxCombo,
			IsRanked = globalRank is not null,
			GradeCounts = new BanchoGradeCounts
			{
				SS = stats.SSCount,
				SSH = stats.SSPlusCount,
				S = stats.SCount,
				SH = stats.SPlusCount,
				A = stats.ACount,
			},
			User = user,
		};
	}

	private static (int Current, int Progress) CalculateLevel(long totalScore)
	{
		int level = 1;
		while (ScoreForLevel(level + 1) <= totalScore)
			level++;

		long currentReq = ScoreForLevel(level);
		long nextReq = ScoreForLevel(level + 1);
		int progress =
			nextReq > currentReq
				? (int)((totalScore - currentReq) * 100 / (nextReq - currentReq))
				: 0;

		return (level, Math.Clamp(progress, 0, 99));
	}

	private static long ScoreForLevel(int n)
	{
		if (n <= 1)
			return 0;

		if (n <= 100)
			return (long)(
				5000.0 / 3.0 * (4L * n * n * n - 3L * n * n - n) + 1.25 * Math.Pow(1.8, n - 60)
			);

		return 26_931_190_827L + 99_999_999_999L * (n - 100);
	}
}

public class BanchoLevelInfo
{
	public int Current { get; set; } = 1;
	public int Progress { get; set; }
}

public class BanchoGradeCounts
{
	[JsonPropertyName("ss")]
	public int SS { get; set; }

	[JsonPropertyName("ssh")]
	public int SSH { get; set; }

	[JsonPropertyName("s")]
	public int S { get; set; }

	[JsonPropertyName("sh")]
	public int SH { get; set; }

	[JsonPropertyName("a")]
	public int A { get; set; }
}

public class BanchoKudosu
{
	public int Total { get; set; }
	public int Available { get; set; }
}

public class BanchoUserPage
{
	public string Html { get; set; } = string.Empty;
	public string Raw { get; set; } = string.Empty;
}

public class BanchoUserCover
{
	public string? CustomUrl { get; set; }
	public string Url { get; set; } = string.Empty;
	public int? Id { get; set; }
}
