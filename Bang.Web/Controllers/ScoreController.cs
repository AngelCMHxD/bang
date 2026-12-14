using System.Text.Json;
using Bang.Database;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/scores")]
public class ScoreController(BangDbContext db) : ControllerBase
{
	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	[HttpGet("{scoreId:long}/download")]
	public async Task<IActionResult> DownloadReplay(long scoreId)
	{
		var score = await db.Scores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == scoreId);

		if (score is null)
			return NotFound();

		string replayFilePath = Path.Combine(BanchoScore.replayDirectory, $"{score.Id}.osr");

		if (!System.IO.File.Exists(replayFilePath))
			return NotFound();

		return PhysicalFile(replayFilePath, "application/x-osu-replay", $"{score.Id}.osr");
	}

	[HttpGet("{ruleset}/{scoreId:long}")]
	[HttpGet("{scoreId:long}")]
	public async Task<IActionResult> GetScore(long scoreId, string? ruleset = null)
	{
		int? rulesetId = null;
		if (ruleset is not null)
			rulesetId = BanchoUser.ParseRulesetId(ruleset);

		var score = await db
			.Scores.AsNoTracking()
			.Include(s => s.User)
			.Include(s => s.Beatmap)
				.ThenInclude(b => b.Beatmapset)
			.FirstOrDefaultAsync(s => s.Id == scoreId);

		if (score is null || (rulesetId is not null && score.RulesetId != rulesetId))
			return NotFound();

		var response = BanchoScore.FromEntity(score);

		return BanchoJsonResult(response);
	}
}
