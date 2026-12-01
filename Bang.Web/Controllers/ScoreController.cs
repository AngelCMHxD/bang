using System.Security.Claims;
using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/beatmaps/{beatmapId:int}")]
public class ScoreController(BangDbContext db) : ControllerBase
{
    private int GetCurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
    
    private static int ParseRulesetId(string? rulesetId)
    {
        if (string.IsNullOrWhiteSpace(rulesetId))
            return 0;

        switch (rulesetId)
        {
            case "taiko":
                return 1;
            case "fruits":
                return 2;
            case "mania":
                return 3;
            default:
                return 0;
        }
    }
    
    [Authorize]
    [HttpPost("solo/scores")]
    public async Task<IActionResult> IssueScoreToken(
        int beatmapId,
        [FromForm(Name = "ruleset_id")] int rulesetId,
        [FromForm(Name = "beatmap_hash")] string? beatmapHash,
        [FromForm(Name = "version_hash")] string? versionHash,
        CancellationToken ct
    ) {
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

        return Content(JsonSerializer.Serialize(new { id = scoreToken.Id }, BanchoJson.Options), "application/json");
    }

    [HttpPut("solo/scores/{tokenId:int}")]
    public async Task<IActionResult> SubmitScore(int beatmapId, int tokenId, CancellationToken ct)
    {
        int userId = GetCurrentUserId();
        
        var token = await db.ScoreTokens
            .FirstOrDefaultAsync(t => t.Id == tokenId && t.UserId == userId && t.BeatmapId == beatmapId, ct);
        
        if (token == null)
            return NotFound(new { error = "Score token not found" });
        
        if (token.IsUsed)
            return BadRequest(new { error = "Score token already used" });
        
        SubmitSoloScoreRequest? req = await JsonSerializer.DeserializeAsync<SubmitSoloScoreRequest>(Request.Body, BanchoJson.Options, ct);
        
        if (req == null)
            return BadRequest(new { error = "Invalid payload" });
        
        token.IsUsed = true;
        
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
            ModsJson = req.Mods.ValueKind == JsonValueKind.Undefined ? "[]" : req.Mods.GetRawText(),
            StatisticsJson = req.Statistics.ValueKind == JsonValueKind.Undefined ? "{}" : req.Statistics.GetRawText(),
            MaximumStatisticsJson = req.MaximumStatistics.ValueKind == JsonValueKind.Undefined ? "{}" : req.MaximumStatistics.GetRawText(),
            StartedAt = req.StartedAt,
            EndedAt = req.EndedAt,
        };
        
        db.Scores.Add(score);
        await db.SaveChangesAsync(ct);
        
        score.User = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        
        return Content(JsonSerializer.Serialize(BanchoScore.FromEntity(score), BanchoJson.Options), "application/json");
    }
    

}