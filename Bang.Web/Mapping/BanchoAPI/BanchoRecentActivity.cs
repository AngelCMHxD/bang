using System.Text.Json.Serialization;
using Bang.Database.Entities;

namespace Bang.Web.Mapping.BanchoAPI;

public class BanchoRecentActivity
{
	public long Id { get; set; }

	[JsonPropertyName("createdAt")]
	public DateTimeOffset CreatedAt { get; set; }

	public string Type { get; set; } = string.Empty;

	[JsonPropertyName("scoreRank")]
	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? ScoreRank { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public int? Rank { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public string? Mode { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public BanchoRecentActivityBeatmap? Beatmap { get; set; }
	public BanchoRecentActivityUser User { get; set; } = null!;

	public static BanchoRecentActivity FromEntity(RecentActivity activity) =>
		new()
		{
			Id = activity.Id,
			CreatedAt = activity.CreatedAt,
			Type = activity.Type,
			ScoreRank = activity.ScoreRank,
			Rank = activity.Rank,
			Mode = activity.RulesetId is { } rulesetId
				? BanchoUser.GetRulesetShortName(rulesetId)
				: null,
			Beatmap = activity.Beatmap is null
				? null
				: new BanchoRecentActivityBeatmap
				{
					Title =
						$"{activity.Beatmap.Beatmapset.Artist} - {activity.Beatmap.Beatmapset.Title} [{activity.Beatmap.Version}]",
					Url = $"/b/{activity.Beatmap.Id}",
				},
			User = new BanchoRecentActivityUser
			{
				Username = activity.User.Username,
				Url = $"/u/{activity.User.Id}",
			},
		};
}

public class BanchoRecentActivityBeatmap
{
	public string Title { get; set; } = string.Empty;
	public string Url { get; set; } = string.Empty;
}

public class BanchoRecentActivityUser
{
	public string Username { get; set; } = string.Empty;
	public string Url { get; set; } = string.Empty;
}
