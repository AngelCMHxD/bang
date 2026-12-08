using System.Globalization;
using System.Text.Json;
using Bang.Database;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/rankings")]
public class RankingsController(BangDbContext db) : ControllerBase
{
	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	[HttpGet("{mode}/{type}")]
	public async Task<IActionResult> GetRankings(
		string mode,
		string type,
		CancellationToken ct,
		[FromQuery] int page = 1,
		[FromQuery] string? country = null
	)
	{
		page = Math.Max(page, 1);
		int rulesetId = BanchoUser.ParseRulesetId(mode);

		return type.ToLowerInvariant() switch
		{
			"performance" => await GetUserRankings(rulesetId, false, page, country, ct),
			"score" => await GetUserRankings(rulesetId, true, page, country, ct),
			"country" => await GetCountryRankings(rulesetId, page, ct),
			_ => NotFound(),
		};
	}

	private async Task<IActionResult> GetUserRankings(
		int rulesetId,
		bool byScore,
		int page,
		string? country,
		CancellationToken ct
	)
	{
		var query = db
			.UserStatistics.AsNoTracking()
			.Include(s => s.User)
			.Where(s => s.RulesetId == rulesetId && !s.User.IsBot);

		if (!string.IsNullOrWhiteSpace(country))
		{
			string code = country.ToUpperInvariant().Trim();
			query = query.Where(s => s.User.CountryCode == code);
		}

		int total = await query.CountAsync(ct);

		var ordered = byScore
			? query.OrderByDescending(s => s.RankedScore).ThenBy(s => s.UserId)
			: query.OrderByDescending(s => s.PP).ThenBy(s => s.UserId);

		int offset = (page - 1) * 50;
		var items = await ordered.Skip(offset).Take(50).ToListAsync(ct);

		var rankings = items
			.Select(
				(s, i) =>
					BanchoUserStatistics.FromEntity(
						s,
						globalRank: offset + i + 1,
						user: BanchoUser.FromEntity(s.User, rulesetId)
					)
			)
			.ToArray();

		return BanchoJsonResult(new { Ranking = rankings, Total = total });
	}

	private async Task<IActionResult> GetCountryRankings(
		int rulesetId,
		int page,
		CancellationToken ct
	)
	{
		var query = db
			.UserStatistics.AsNoTracking()
			.Include(s => s.User)
			.Where(s =>
				s.RulesetId == rulesetId
				&& !s.User.IsBot
				&& !string.IsNullOrWhiteSpace(s.User.CountryCode)
			);

		var newQuery = await query
			.GroupBy(s => s.User.CountryCode)
			.Select(g => new
			{
				Code = g.Key == "XX" ? "Unknown" : g.Key,
				ActiveUsers = g.Count(),
				PlayCount = g.Sum(s => s.PlayCount),
				RankedScore = g.Sum(s => s.RankedScore),
				Performance = (long)g.Sum(s => s.PP),
			})
			.OrderByDescending(c => c.Performance)
			.ToListAsync(ct);

		int total = newQuery.Count;

		var pageContent = newQuery.Skip((page - 1) * 50).Take(50).ToList();

		var rankings = pageContent
			.Select(s => new
			{
				s.Code,
				s.ActiveUsers,
				s.PlayCount,
				s.RankedScore,
				Performance = s.Performance,
				Country = new { s.Code, Name = GetCountryName(s.Code) },
			})
			.ToArray();

		return BanchoJsonResult(new { Ranking = rankings, Total = total });
	}

	private static string GetCountryName(string code)
	{
		try
		{
			var region = new RegionInfo(code);
			return region.EnglishName;
		}
		catch
		{
			return code;
		}
	}
}
