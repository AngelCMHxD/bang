using System.Net.WebSockets;
using System.Security.Claims;
using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Auth;
using Bang.Web.Mapping;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using osu.Game.Users;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2")]
public class UsersController(BangDbContext db) : ControllerBase
{
	private async Task<IActionResult> BuildUserResponse(
		IQueryable<User> user,
		string? ruleset,
		CancellationToken ct
	)
	{
		var userEntity = await user.AsNoTracking()
			.Include(u => u.Statistics)
			.FirstOrDefaultAsync(ct);

		if (userEntity is null)
			return NotFound();

		int rulesetId = ruleset switch
		{
			"taiko" => 1,
			"fruits" => 2,
			"mania" => 3,
			_ => 0,
		};
		var stats = userEntity.Statistics.FirstOrDefault(s => s.RulesetId == rulesetId);

		if (stats is not { PP: > 0 })
			return Ok(BanchoUser.FromEntity(userEntity, rulesetId, null, null));

		int? globalRank =
			await db.UserStatistics.CountAsync(s => s.RulesetId == rulesetId && s.PP > stats.PP, ct)
			+ 1;

		int? countryRank = null;
		if (!string.IsNullOrEmpty(userEntity.CountryCode))
		{
			countryRank =
				await db.UserStatistics.CountAsync(
					s =>
						s.RulesetId == rulesetId
						&& s.PP > stats.PP
						&& s.User.CountryCode == userEntity.CountryCode,
					ct
				) + 1;
		}

		var apiUser = BanchoUser.FromEntity(userEntity, rulesetId, globalRank, countryRank);
		return Content(JsonSerializer.Serialize(apiUser, BanchoJson.Options), "application/json");
	}

	[Authorize]
	[HttpGet("me/{ruleset?}")]
	public async Task<IActionResult> GetMe(string? ruleset, CancellationToken ct)
	{
		int userId = User.GetUserId();

		var user = db.Users.Where(u => u.Id == userId);
		return await BuildUserResponse(user, ruleset, ct);
	}

	[HttpGet("users/{user:string}/{ruleset?}")]
	public async Task<IActionResult> GetUser(
		string user,
		string? ruleset,
		[FromQuery] string? key,
		CancellationToken ct
	)
	{
		if (key != "username" && int.TryParse(user, out int userId))
		{
			var query = db.Users.Where(u => u.Id == userId);
			return await BuildUserResponse(query, ruleset, ct);
		}

		var usernameQuery = db.Users.Where(u => u.Username.ToLower() == user.ToLower());
		return await BuildUserResponse(usernameQuery, ruleset, ct);
	}

	[HttpGet("friends")]
	public async Task<IActionResult> GetFriends(CancellationToken ct)
	{
		return Ok(Array.Empty<object>());
	}

	[HttpGet("blocks")]
	public async Task<IActionResult> GetBlocks(CancellationToken ct)
	{
		return Ok(Array.Empty<object>());
	}

	[HttpGet("notifications")]
	public async Task<IActionResult> GetNotifications(CancellationToken ct)
	{
		return Ok(
			new
			{
				has_more = false,
				notifications = Array.Empty<object>(),
				unread_count = 0,
				notification_endpoint = $"ws://{HttpContext.Request.Host}/api/v2/notifications/websocket",
			}
		);
	}

	[HttpGet("seasonal-backgrounds")]
	public async Task<IActionResult> GetSeasonalBackgrounds(CancellationToken ct)
	{
		return Ok(
			new { ends_at = DateTimeOffset.Now.AddDays(7), backgrounds = Array.Empty<object>() }
		);
	}

	[HttpGet("notifications/websocket")]
	public async Task<IActionResult> GetNotificationWebsocket(CancellationToken ct)
	{
		if (!HttpContext.WebSockets.IsWebSocketRequest)
			return BadRequest();

		using var webSocket = await HttpContext.WebSockets.AcceptWebSocketAsync();
		var buffer = new byte[1024];

		while (webSocket.State == WebSocketState.Open)
		{
			var result = await webSocket.ReceiveAsync(buffer, HttpContext.RequestAborted);
			if (result.MessageType == WebSocketMessageType.Close)
				await webSocket.CloseAsync(
					WebSocketCloseStatus.NormalClosure,
					"Closing",
					HttpContext.RequestAborted
				);
		}

		return Empty;
	}

	[HttpGet("users/{userId:int}/scores/{type}")]
	public async Task<IActionResult> GetUserScores(
		int userId,
		string type,
		CancellationToken ct,
		[FromQuery] string? mode = null,
		[FromQuery] int limit = 50,
		[FromQuery] int offset = 0,
		[FromQuery(Name = "include_fails")] string? includeFails = null
	)
	{
		limit = Math.Clamp(limit, 1, 100);
		offset = Math.Max(offset, 0);
		int rulesetId = BanchoUser.ParseRulesetId(mode);
		bool withFails =
			includeFails == "1"
			|| string.Equals(includeFails, "true", StringComparison.OrdinalIgnoreCase);

		List<Score> scores = type.ToLowerInvariant() switch
		{
			"best" => await GetBestScoresAsync(userId, rulesetId, offset, limit, ct),
			"recent" => await GetRecentScoresAsync(userId, rulesetId, withFails, offset, limit, ct),
			"firsts" => await GetFirstPlaceScoresAsync(userId, rulesetId, offset, limit, ct),
			_ => [],
		};

		var payload = scores.Select(BanchoScore.FromEntity).ToList();

		return Content(JsonSerializer.Serialize(payload, BanchoJson.Options), "application/json");
	}

	private IQueryable<Score> ScoreDetails() =>
		db
			.Scores.AsNoTracking()
			.Include(s => s.User)
			.Include(s => s.Beatmap)
				.ThenInclude(b => b.Beatmapset);

	private Task<List<Score>> GetBestScoresAsync(
		int userId,
		int rulesetId,
		int offset,
		int limit,
		CancellationToken ct
	)
	{
		var bestIds = db
			.Scores.Where(s =>
				s.UserId == userId
				&& s.RulesetId == rulesetId
				&& s.Passed
				&& s.IsRanked
				&& s.PP != null
			)
			.GroupBy(s => s.BeatmapId)
			.Select(g =>
				g.OrderByDescending(s => s.PP)
					.ThenByDescending(s => s.TotalScore)
					.Select(s => new { s.Id, PP = s.PP!.Value })
					.First()
			)
			.OrderByDescending(x => x.PP)
			.Skip(offset)
			.Take(limit)
			.Select(x => x.Id);

		return ScoreDetails()
			.Where(s => bestIds.Contains(s.Id))
			.OrderByDescending(s => s.PP)
			.ToListAsync(ct);
	}

	private Task<List<Score>> GetRecentScoresAsync(
		int userId,
		int rulesetId,
		bool includeFails,
		int offset,
		int limit,
		CancellationToken ct
	)
	{
		var query = ScoreDetails().Where(s => s.UserId == userId && s.RulesetId == rulesetId);

		if (!includeFails)
			query = query.Where(s => s.Passed);

		return query
			.OrderByDescending(s => s.EndedAt)
			.ThenByDescending(s => s.Id)
			.Skip(offset)
			.Take(limit)
			.ToListAsync(ct);
	}

	private Task<List<Score>> GetFirstPlaceScoresAsync(
		int userId,
		int rulesetId,
		int offset,
		int limit,
		CancellationToken ct
	)
	{
		return ScoreDetails()
			.Where(s =>
				s.UserId == userId
				&& s.RulesetId == rulesetId
				&& s.Passed
				&& s.IsRanked
				&& !db.Scores.Any(other =>
					other.BeatmapId == s.BeatmapId
					&& other.RulesetId == rulesetId
					&& other.Passed
					&& other.IsRanked
					&& (
						other.TotalScore > s.TotalScore
						|| (other.TotalScore == s.TotalScore && other.Id < s.Id)
					)
				)
			)
			.OrderByDescending(s => s.EndedAt)
			.ThenByDescending(s => s.Id)
			.Skip(offset)
			.Take(limit)
			.ToListAsync(ct);
	}
}
