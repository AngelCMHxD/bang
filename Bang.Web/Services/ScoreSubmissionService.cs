using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Hubs;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Spectator;
using osu.Game.Replays;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Replays;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using JsonSerializer = System.Text.Json.JsonSerializer;
using Score = Bang.Database.Entities.Score;

namespace Bang.Web.Services;

public class ScoreSubmissionService(
	BangDbContext db,
	ScoringCalculatorService scoringCalculatorService,
	ReplayBufferService replayBufferService,
	IHubContext<SpectatorHub, ISpectatorClient> hubContext
)
{
	public async Task<IActionResult> SubmitScore(
		int userId,
		SubmitSoloScoreRequest? req,
		int? beatmapId,
		long tokenId,
		CancellationToken ct,
		Action<long>? onScoreSaved = null
	)
	{
		var token = await db.ScoreTokens.FirstOrDefaultAsync(
			t =>
				t.Id == tokenId
				&& t.UserId == userId
				&& (beatmapId == null || t.BeatmapId == beatmapId),
			ct
		);

		if (token == null)
			return new NotFoundObjectResult(new { error = "Score token not found" });

		if (token.IsUsed)
			return new BadRequestObjectResult(new { error = "Score token already used" });

		if (req == null)
			return new BadRequestObjectResult(new { error = "Invalid payload" });

		var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
		if (user == null)
			return new BadRequestObjectResult(new { error = "User not found" });

		int resolvedBeatmapId = beatmapId ?? token.BeatmapId;

		token.IsUsed = true;

		string modsJson =
			req.Mods.ValueKind == JsonValueKind.Undefined ? "[]" : req.Mods.GetRawText();

		Score score = new Score
		{
			UserId = userId,
			BeatmapId = resolvedBeatmapId,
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
			resolvedBeatmapId,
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
		await RecordRecentActivityAsync(userId, score, ct);

		score.User = user;

		onScoreSaved?.Invoke(score.Id);

		// this honestly feels so wrong... but it's probably how the official server does it ¯\_(ツ)_/¯
		_ = Task.Run(async () =>
		{
			await Task.Delay(1000);
			await hubContext.Clients.User(userId.ToString()).UserScoreProcessed(userId, score.Id);
		});

		return new ContentResult
		{
			Content = JsonSerializer.Serialize(BanchoScore.FromEntity(score), BanchoJson.Options),
			ContentType = "application/json",
			StatusCode = 200,
		};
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

		if (newScore.PP <= 0)
			return;

		var higherRanked = db.UserStatistics.Where(s =>
			s.RulesetId == newScore.RulesetId && !s.User.IsBot && s.PP > stats.PP
		);

		var newRank = await higherRanked.CountAsync(ct) + 1;
		var today = DateOnly.FromDateTime(DateTime.UtcNow);

		var existingRankHistory = await db.UserRankHistories.FirstOrDefaultAsync(
			h => h.UserId == userId && h.RulesetId == newScore.RulesetId && h.Date == today,
			ct
		);

		if (existingRankHistory is null)
		{
			var newRankHistory = new UserRankHistory
			{
				UserId = userId,
				RulesetId = newScore.RulesetId,
				Date = today,
				Rank = newRank,
			};

			await db.UserRankHistories.AddAsync(newRankHistory, ct);
		}
		else
		{
			existingRankHistory.Rank = newRank;
		}

		await db.SaveChangesAsync(ct);
	}

	private async Task RecordRecentActivityAsync(int userId, Score score, CancellationToken ct)
	{
		if (!score.Passed || !score.IsRanked)
			return;

		var oldPlayerBest = await db
			.Scores.AsNoTracking()
			.Where(s =>
				s.UserId == userId
				&& s.RulesetId == score.RulesetId
				&& s.Passed
				&& s.IsRanked
				&& s.BeatmapId == score.BeatmapId
				&& s.Id != score.Id
			)
			.OrderByDescending(s => s.TotalScore)
			.FirstOrDefaultAsync(ct);

		if (oldPlayerBest is not null && oldPlayerBest.TotalScore >= score.TotalScore)
			return;

		var firstPlaceScore = await db
			.Scores.AsNoTracking()
			.Where(s =>
				s.BeatmapId == score.BeatmapId
				&& s.RulesetId == score.RulesetId
				&& s.Passed
				&& s.IsRanked
				&& s.Id != score.Id
			)
			.OrderByDescending(s => s.TotalScore)
			.ThenBy(s => s.Id)
			.Take(1)
			.FirstOrDefaultAsync(ct);

		var scoreRank =
			await db
				.Scores.AsNoTracking()
				.Where(s =>
					s.BeatmapId == score.BeatmapId
					&& s.RulesetId == score.RulesetId
					&& s.Passed
					&& s.IsRanked
					&& s.Id != score.Id
					&& (
						s.TotalScore > score.TotalScore
						|| (s.TotalScore == score.TotalScore && s.Id < score.Id)
					)
				)
				.Select(s => s.UserId)
				.Distinct()
				.CountAsync(ct) + 1;

		if (scoreRank > 1000)
			return;

		var activity = new RecentActivity
		{
			UserId = userId,
			Type = "rank",
			CreatedAt = DateTimeOffset.UtcNow,
			BeatmapId = score.BeatmapId,
			RulesetId = score.RulesetId,
			Rank = scoreRank,
			ScoreRank = score.Rank,
		};

		await db.RecentActivities.AddAsync(activity, ct);

		if (scoreRank == 1 && firstPlaceScore is not null && firstPlaceScore.UserId != userId)
		{
			var firstPlaceActivity = new RecentActivity
			{
				UserId = firstPlaceScore.UserId,
				Type = "rankLost",
				CreatedAt = DateTimeOffset.UtcNow,
				BeatmapId = score.BeatmapId,
				RulesetId = score.RulesetId,
				ScoreRank = firstPlaceScore.Rank,
			};

			await db.RecentActivities.AddAsync(firstPlaceActivity, ct);
		}

		await db.SaveChangesAsync(ct);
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
}
