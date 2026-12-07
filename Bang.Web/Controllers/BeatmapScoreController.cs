using System.Security.Claims;
using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Replays;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Replays;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using JsonSerializer = System.Text.Json.JsonSerializer;
using Score = Bang.Database.Entities.Score;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/beatmaps/{beatmapId:int}")]
public class BeatmapScoreController(
	BangDbContext db,
	ScoringCalculatorService scoringCalculatorService,
	ReplayBufferService replayBufferService
) : ControllerBase
{
	private int GetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!;
		return int.Parse(id);
	}

	private static int ParseRulesetId(string? rulesetId)
	{
		if (string.IsNullOrWhiteSpace(rulesetId))
			return 0;

		return rulesetId switch
		{
			"taiko" => 1,
			"fruits" => 2,
			"mania" => 3,
			_ => 0,
		};
	}

	[Authorize]
	[HttpPost("solo/scores")]
	public async Task<IActionResult> IssueScoreToken(
		int beatmapId,
		[FromForm(Name = "ruleset_id")] int rulesetId,
		[FromForm(Name = "beatmap_hash")] string? beatmapHash,
		[FromForm(Name = "version_hash")] string? versionHash,
		CancellationToken ct
	)
	{
		int userId = GetCurrentUserId();

		bool beatmapExists = await db.Beatmaps.AnyAsync(b => b.Id == beatmapId, ct);
		if (!beatmapExists)
		{
			return NotFound(new { error = "Beatmap not found" });
		}

		var scoreToken = new ScoreToken
		{
			UserId = userId,
			BeatmapId = beatmapId,
			RulesetId = rulesetId,
			BeatmapHash = beatmapHash,
			VersionHash = versionHash,
		};

		db.ScoreTokens.Add(scoreToken);
		await db.SaveChangesAsync(ct);

		return Content(
			JsonSerializer.Serialize(new { id = scoreToken.Id }, BanchoJson.Options),
			"application/json"
		);
	}

	[Authorize]
	[HttpPut("solo/scores/{tokenId:int}")]
	public async Task<IActionResult> SubmitScore(int beatmapId, int tokenId, CancellationToken ct)
	{
		int userId = GetCurrentUserId();

		var token = await db.ScoreTokens.FirstOrDefaultAsync(
			t => t.Id == tokenId && t.UserId == userId && t.BeatmapId == beatmapId,
			ct
		);

		if (token == null)
			return NotFound(new { error = "Score token not found" });

		if (token.IsUsed)
			return BadRequest(new { error = "Score token already used" });

		SubmitSoloScoreRequest? req = await JsonSerializer.DeserializeAsync<SubmitSoloScoreRequest>(
			Request.Body,
			BanchoJson.Options,
			ct
		);

		if (req == null)
			return BadRequest(new { error = "Invalid payload" });

		var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
		if (user == null)
			return BadRequest(new { error = "User not found" });

		token.IsUsed = true;

		string modsJson =
			req.Mods.ValueKind == JsonValueKind.Undefined ? "[]" : req.Mods.GetRawText();

		Score score = new Score
		{
			UserId = userId,
			BeatmapId = beatmapId,
			RulesetId = token.RulesetId,
			TotalScore = req.TotalScore,
			Accuracy = req.Accuracy,
			MaxCombo = req.MaxCombo,
			Rank = req.Rank,
			Passed = req.Passed,
			ModsAcronyms = ExtractModAcronyms(modsJson),
			ModsJson = modsJson,
			StatisticsJson =
				req.Statistics.ValueKind == JsonValueKind.Undefined
					? "{}"
					: req.Statistics.GetRawText(),
			MaximumStatisticsJson =
				req.MaximumStatistics.ValueKind == JsonValueKind.Undefined
					? "{}"
					: req.MaximumStatistics.GetRawText(),
			StartedAt = req.StartedAt,
			EndedAt = req.EndedAt,
		};

		var (pp, legacyScore, isRanked) = await scoringCalculatorService.CalculateAsync(
			beatmapId,
			score,
			ct
		);

		score.PP = pp;
		score.LegacyScore = legacyScore;
		score.IsRanked = isRanked;

		List<ReplayFrame>? frames = replayBufferService.EndSession(token.Id);

		db.Scores.Add(score);
		await db.SaveChangesAsync(ct);

		if (frames is { Count: > 0 })
		{
			Ruleset ruleset = score.RulesetId switch
			{
				1 => new TaikoRuleset(),
				2 => new CatchRuleset(),
				3 => new ManiaRuleset(),
				_ => new OsuRuleset(),
			};

			var apiMods = JsonConvert.DeserializeObject<APIMod[]?>(score.ModsJson) ?? [];
			var mods = apiMods.Select(m => m.ToMod(ruleset)).ToArray();

			var statistics = JsonConvert.DeserializeObject<Dictionary<HitResult, int>>(
				score.StatisticsJson
			) ?? new();

			var maximumStatistics = JsonConvert.DeserializeObject<Dictionary<HitResult, int>>(
				score.MaximumStatisticsJson
			) ?? new();

			var osuScore = new osu.Game.Scoring.Score
			{
				ScoreInfo = new ScoreInfo
				{
					OnlineID = score.Id,
					TotalScore = score.TotalScore,
					MaxCombo = score.MaxCombo,
					Accuracy = score.Accuracy,
					Passed = score.Passed,
					Date = score.EndedAt,
					Ruleset = ruleset.RulesetInfo,
					Mods = mods,
					Statistics = statistics,
					MaximumStatistics = maximumStatistics,
					BeatmapInfo = new BeatmapInfo
					{
						OnlineID = score.BeatmapId,
						MD5Hash = token.BeatmapHash ?? string.Empty,
					},
					User = new APIUser { Id = userId, Username = user.Username },
				},
				Replay = new Replay { Frames = frames },
			};

			Directory.CreateDirectory(BanchoScore.replayDirectory);

			string replayFilePath = Path.Combine(BanchoScore.replayDirectory, $"{score.Id}.osr");

			await using var fs = System.IO.File.Create(replayFilePath);
			new LegacyScoreEncoder(osuScore, null).Encode(fs);

			score.HasReplay = true;
			await db.SaveChangesAsync(ct);
		}

		await UpdateUserStats(userId, score, ct);

		score.User = user;

		return Content(
			JsonSerializer.Serialize(BanchoScore.FromEntity(score), BanchoJson.Options),
			"application/json"
		);
	}

	private static string[] ExtractModAcronyms(string modsJson)
	{
		using var doc = JsonDocument.Parse(modsJson);
		if (doc.RootElement.ValueKind != JsonValueKind.Array)
			return [];

		return doc
			.RootElement.EnumerateArray()
			.Select(m =>
				m.TryGetProperty("acronym", out var a)
					? a.GetString()?.ToUpperInvariant() ?? ""
					: ""
			)
			.Where(a => a.Length > 0)
			.Distinct()
			.OrderBy(a => a, StringComparer.Ordinal)
			.ToArray();
	}

	[Authorize]
	[HttpGet("scores")]
	public async Task<IActionResult> GetScores(
		int beatmapId,
		CancellationToken ct,
		[FromQuery] string mode = "osu",
		[FromQuery] string type = "global",
		[FromQuery(Name = "mods[]")] string[]? mods = null
	)
	{
		int userId = GetCurrentUserId();
		int rulesetId = ParseRulesetId(mode);

		var query = db
			.Scores.AsNoTracking()
			.Include(s => s.User)
			.Where(s =>
				s.BeatmapId == beatmapId && s.RulesetId == rulesetId && s.Passed && s.IsRanked
			);

		if (type == "country")
		{
			string? countryCode = await db
				.Users.Where(u => u.Id == userId)
				.Select(u => u.CountryCode)
				.FirstOrDefaultAsync(ct);

			if (!string.IsNullOrEmpty(countryCode))
			{
				query = query.Where(s => s.User.CountryCode == countryCode);
			}
		}

		if (type == "friend")
		{
			var friendIds = await db
				.Relationships.AsNoTracking()
				.Where(r => r.UserId == userId && r.Type == RelationshipType.Friend)
				.Select(r => r.TargetId)
				.ToListAsync(ct);

			friendIds.Add(userId);

			query = query.Where(s => friendIds.Contains(s.UserId));
		}

		if (mods is { Length: > 0 })
		{
			var targetMods = mods.Select(m => m.ToUpperInvariant())
				.Where(m => m != "NM")
				.Distinct()
				.OrderBy(m => m, StringComparer.Ordinal)
				.ToArray();

			query = query.Where(s => s.ModsAcronyms == targetMods);
		}

		var rawScores = await query
			.OrderByDescending(s => s.TotalScore)
			.ThenBy(s => s.Id)
			.ToListAsync(ct);

		var onePerUser = rawScores
			.GroupBy(s => s.UserId)
			.Select(g => g.First())
			.OrderByDescending(s => s.TotalScore)
			.ThenBy(s => s.Id)
			.ToList();

		var top50 = onePerUser.Take(50).Select(s => BanchoScore.FromEntity(s)).ToList();

		int index = onePerUser.FindIndex(s => s.UserId == userId);

		BanchoUserBeatmapScore? userScore = null;
		if (index >= 0)
		{
			userScore = new BanchoUserBeatmapScore()
			{
				Score = BanchoScore.FromEntity(onePerUser[index]),
				Position = index + 1,
			};
		}

		return Content(
			JsonSerializer.Serialize(
				new BanchoBeatmapScores() { Scores = top50, UserScore = userScore },
				BanchoJson.Options
			),
			"application/json"
		);
	}

	private async Task UpdateUserStats(int userId, Score newScore, CancellationToken ct)
	{
		var stats = await db.UserStatistics.FirstOrDefaultAsync(
			s => s.UserId == userId && s.RulesetId == newScore.RulesetId,
			ct
		);

		if (stats == null) // just in case
		{
			stats = new UserStatistic { UserId = userId, RulesetId = newScore.RulesetId };
			db.UserStatistics.Add(stats);
		}

		long classicScore = newScore.LegacyScore ?? newScore.TotalScore;

		stats.PlayCount += 1;
		stats.TotalScore += classicScore;

		if (!newScore.Passed || !newScore.IsRanked)
		{
			await db.SaveChangesAsync(ct);
			return;
		}

		if (newScore.MaxCombo > stats.MaxCombo)
			stats.MaxCombo = newScore.MaxCombo;

		if (newScore.IsRanked)
		{
			long prevBestScore = await db
				.Scores.Where(s =>
					s.UserId == userId
					&& s.RulesetId == newScore.RulesetId
					&& s.Passed
					&& s.IsRanked
					&& s.BeatmapId == newScore.BeatmapId
					&& s.Id != newScore.Id
				)
				.Select(s => s.LegacyScore ?? (long?)s.TotalScore)
				.MaxAsync(ct)
				?? 0;

			if (classicScore > prevBestScore)
				stats.RankedScore += classicScore - prevBestScore;
		}

		var passedScores = await db
			.Scores.AsNoTracking()
			.Where(s =>
				s.UserId == userId && s.RulesetId == newScore.RulesetId && s.Passed && s.IsRanked
			)
			.Select(s => new
			{
				s.BeatmapId,
				s.PP,
				s.Accuracy,
				s.TotalScore,
				s.Rank,
			})
			.ToListAsync(ct);

		var bestGradePerMap = passedScores
			.GroupBy(s => s.BeatmapId)
			.Select(g => g.OrderByDescending(x => x.TotalScore).First().Rank)
			.ToList();

		stats.SSCount = bestGradePerMap.Count(r => r == "X");
		stats.SSPlusCount = bestGradePerMap.Count(r => r == "XH");
		stats.SCount = bestGradePerMap.Count(r => r == "S");
		stats.SPlusCount = bestGradePerMap.Count(r => r == "SH");
		stats.ACount = bestGradePerMap.Count(r => r == "A");

		var bestPPPerMap = passedScores
			.Where(s => s.PP != null)
			.GroupBy(s => s.BeatmapId)
			.Select(g => g.OrderByDescending(x => x.PP!.Value).First())
			.OrderByDescending(x => x.PP!.Value)
			.ToList();

		double weightedPp = 0;
		double weightedAcc = 0;
		double weightSum = 0;

		for (int i = 0; i < Math.Min(bestPPPerMap.Count, 100); i++)
		{
			double weight = Math.Pow(0.95, i);
			weightedPp += bestPPPerMap[i].PP!.Value * weight;
			weightedAcc += bestPPPerMap[i].Accuracy * weight;
			weightSum += weight;
		}

		double bonusPp = 416.6667 * (1.0 - Math.Pow(0.995, Math.Min(bestPPPerMap.Count, 1000)));
		stats.PP = weightedPp + bonusPp;

		if (weightSum > 0)
			stats.Accuracy = (weightedAcc / weightSum) * 100.0;

		await db.SaveChangesAsync(ct);
	}
}
