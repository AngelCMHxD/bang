using Bang.Database.Entities;
using Newtonsoft.Json;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;
using Score = Bang.Database.Entities.Score;

namespace Bang.Web.Services;

public class ScoringCalculatorService(OsuFileCacheService osuFileCacheService)
{
	public async Task<(double? pp, long? legacyScore, bool isRanked)> CalculateAsync(
		int beatmapId,
		Score score,
		CancellationToken ct
	)
	{
		string? osuFilePath = await osuFileCacheService.GetOsuFilePath(beatmapId, ct);

		if (osuFilePath == null)
			return (null, null, false);

		var workingBeatmap = new FlatWorkingBeatmap(osuFilePath, beatmapId);

		Ruleset ruleset = score.RulesetId switch
		{
			1 => new TaikoRuleset(),
			2 => new CatchRuleset(),
			3 => new ManiaRuleset(),
			_ => new OsuRuleset(),
		};

		var apiMods = JsonConvert.DeserializeObject<APIMod[]>(score.ModsJson) ?? [];
		var mods = apiMods.Select(m => m.ToMod(ruleset)).ToArray();

		var scoreInfo = new ScoreInfo(workingBeatmap.BeatmapInfo, ruleset.RulesetInfo)
		{
			Accuracy = score.Accuracy,
			Mods = mods,
			MaxCombo = score.MaxCombo,
			TotalScore = score.TotalScore,
			Statistics = JsonConvert.DeserializeObject<Dictionary<HitResult, int>>(
				score.StatisticsJson
			) ?? new(),
			MaximumStatistics = JsonConvert.DeserializeObject<Dictionary<HitResult, int>>(
				score.MaximumStatisticsJson
			) ?? new(),
		};

		bool isRanked = mods.All(m => m.Ranked);

		double? pp = null;
		if (scoreInfo.Passed)
		{
			PerformanceCalculator? calculator = ruleset.CreatePerformanceCalculator();

			if (calculator == null)
				return (null, scoreInfo.GetDisplayScore(ScoringMode.Classic), isRanked);

			var attr = await calculator.CalculateAsync(
				scoreInfo,
				ruleset.CreateDifficultyCalculator(workingBeatmap).Calculate(mods),
				ct
			);
			pp = attr.Total;
		}

		return (pp, scoreInfo.GetDisplayScore(ScoringMode.Classic), isRanked);
	}
}
