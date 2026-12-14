using Bang.Database;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/scores")]
public class ScoreController(BangDbContext db) : ControllerBase
{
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
}
