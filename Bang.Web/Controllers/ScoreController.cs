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
    private int GetCurrentUserId()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? User.FindFirstValue("sub")!;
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
            _ => 0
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

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null) return BadRequest();
        
        score.User = user;
        
        return Content(JsonSerializer.Serialize(BanchoScore.FromEntity(score), BanchoJson.Options), "application/json");
    }
    
    private static string[] ExtractModAcronyms(string modsJson)
    {
        using var doc = JsonDocument.Parse(modsJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            return [];

        return doc.RootElement.EnumerateArray()
            .Select(m => m.TryGetProperty("acronym", out var a) ? a.GetString()?.ToUpperInvariant() ?? "" : "")
            .Where(a => a.Length > 0)
            .OrderBy(a => a)
            .ToArray();
    }
    
    [HttpGet("scores")]
    public async Task<IActionResult> GetScores(
        int beatmapId,
        CancellationToken ct,
        [FromQuery] string mode = "osu",
        [FromQuery] string type = "global",
        [FromQuery(Name = "mods[]")] string[]? mods = null
    ) {
        int userId = GetCurrentUserId();
        int rulesetId = ParseRulesetId(mode);
        
        var query = db.Scores.AsNoTracking().Include(s => s.User).Where(s => s.BeatmapId == beatmapId && s.RulesetId == rulesetId && s.Passed);
        
        if (type == "country")
        {
            string? countryCode = await db.Users.Where(u => u.Id == userId).Select(u => u.CountryCode).FirstOrDefaultAsync(ct);
            
            if (!string.IsNullOrEmpty(countryCode))
            {
                query = query.Where(s => s.User.CountryCode == countryCode);
            }
        }

        var rawScores = await query.OrderByDescending(s => s.TotalScore).ThenBy(s => s.Id).ToListAsync(ct);

        if (mods is { Length: > 0 })
        {
            var targetMods = mods
                .Select(m => m.ToUpperInvariant())
                .Where(m => m != "NM")
                .OrderBy(m => m)
                .ToArray();

            rawScores = rawScores
                .Where(s => ExtractModAcronyms(s.ModsJson).SequenceEqual(targetMods))
                .ToList();
        }
        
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
                Position = index + 1
            };
        }
        
        return Content(JsonSerializer.Serialize(new BanchoBeatmapScores()
        {
            Scores = top50,
            UserScore = userScore
        }, BanchoJson.Options), "application/json");
    }

}