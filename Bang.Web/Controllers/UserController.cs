using System.Net.WebSockets;
using System.Security.Claims;
using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Auth;
using Bang.Web.Mapping.BanchoAPI;
using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2")]
public class UsersController(
	BangDbContext db,
	NotificationWebSocketService notificationWebSocketService
) : ControllerBase
{
	private int GetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!;
		return int.Parse(id);
	}

	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	private async Task<IActionResult> BuildUserResponse(
		IQueryable<User> query,
		string? ruleset,
		CancellationToken ct
	)
	{
		var user = await query.AsNoTracking().Include(u => u.Statistics).FirstOrDefaultAsync(ct);

		if (user is null)
			return NotFound();

		int rulesetId = BanchoUser.ParseRulesetId(ruleset);
		var stats = user.Statistics.FirstOrDefault(s => s.RulesetId == rulesetId);

		int? globalRank = null;
		int? countryRank = null;

		if (stats is { PP: > 0 })
		{
			var higherRanked = db.UserStatistics.Where(s =>
				s.RulesetId == rulesetId && !s.User.IsBot && s.PP > stats.PP
			);

			globalRank = await higherRanked.CountAsync(ct) + 1;

			if (!string.IsNullOrWhiteSpace(user.CountryCode))
			{
				countryRank =
					await higherRanked.CountAsync(s => s.User.CountryCode == user.CountryCode, ct)
					+ 1;
			}
		}

		int favouriteBeatmapsetCount = await db.UserFavouriteBeatmapSets.CountAsync(
			f => f.UserId == user.Id,
			ct
		);

		int scoresBestCount = await db
			.Scores.Where(s =>
				s.UserId == user.Id
				&& s.IsRanked
				&& s.RulesetId == rulesetId
				&& s.Passed
				&& s.PP > 0
			)
			.GroupBy(s => s.BeatmapId)
			.Take(200)
			.CountAsync(ct);

		int scoresFirstCount = (await GetFirstPlaceScoreIdsAsync(user.Id, rulesetId, ct)).Count;

		int scoresRecentCount = await db
			.Scores.Where(s =>
				s.UserId == user.Id
				&& s.RulesetId == rulesetId
				&& s.EndedAt >= DateTimeOffset.UtcNow.AddDays(-1)
				&& s.Passed
			)
			.CountAsync(ct);

		int mostPlayedBeatmapsetCount = await db
			.Scores.Where(s => s.UserId == user.Id)
			.GroupBy(s => s.BeatmapId)
			.CountAsync(ct);

		var today = DateOnly.FromDateTime(DateTime.UtcNow);
		var cutoff = today.AddDays(-89);

		var rankHistoryQuery = await db
			.UserRankHistories.AsNoTracking()
			.Where(r => r.UserId == user.Id && r.RulesetId == rulesetId && r.Date >= cutoff)
			.ToDictionaryAsync(r => r.Date, r => r.Rank, ct);

		var rankHistory = new int[90];
		for (int i = 0; i < 90; i++)
		{
			var day = cutoff.AddDays(i);
			if (!rankHistoryQuery.TryGetValue(day, out int rank))
				continue;

			rankHistory[i] = rank;
		}

		if (globalRank.HasValue)
			rankHistory[89] = globalRank.Value;

		return BanchoJsonResult(
			BanchoUser.FromEntity(
				user,
				rulesetId,
				globalRank,
				countryRank,
				favouriteBeatmapsetCount,
				scoresBestCount,
				scoresFirstCount,
				scoresRecentCount,
				mostPlayedBeatmapsetCount,
				rankHistory
			)
		);
	}

	[Authorize]
	[HttpGet("me/{ruleset?}")]
	public Task<IActionResult> GetMe(string? ruleset, CancellationToken ct)
	{
		int userId = User.GetUserId();
		return BuildUserResponse(db.Users.Where(u => u.Id == userId), ruleset, ct);
	}

	[HttpGet("users")]
	[HttpGet("users/lookup")]
	public async Task<IActionResult> GetUsers(
		[FromQuery(Name = "ids[]")] int[]? ids,
		CancellationToken ct
	)
	{
		if (ids is null || ids.Length == 0)
			return BanchoJsonResult(new { Users = Array.Empty<BanchoUser>() });

		var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync(ct);

		return BanchoJsonResult(
			new { Users = users.Select(u => BanchoUser.FromEntity(u)).ToArray() }
		);
	}

	[HttpGet("users/{user}/{ruleset?}")]
	public Task<IActionResult> GetUser(
		string user,
		string? ruleset,
		[FromQuery] string? key,
		CancellationToken ct
	)
	{
		var query =
			key != "username" && int.TryParse(user, out int userId)
				? db.Users.Where(u => u.Id == userId)
				: db.Users.Where(u => EF.Functions.ILike(u.Username, user));

		return BuildUserResponse(query, ruleset, ct);
	}

	[HttpGet("notifications")]
	public IActionResult GetNotifications() =>
		Ok(
			new
			{
				has_more = false,
				notifications = Array.Empty<object>(),
				unread_count = 0,
				notification_endpoint = $"{(HttpContext.Request.IsHttps ? "wss" : "ws")}://{HttpContext.Request.Host}/api/v2/notifications/websocket",
			}
		);

	[HttpGet("seasonal-backgrounds")]
	public IActionResult GetSeasonalBackgrounds() =>
		Ok(new { ends_at = DateTimeOffset.UtcNow.AddDays(7), backgrounds = Array.Empty<object>() });

	[Authorize]
	[HttpGet("notifications/websocket")]
	public async Task<IActionResult> GetNotificationWebsocket(CancellationToken ct)
	{
		if (!HttpContext.WebSockets.IsWebSocketRequest)
			return BadRequest();

		using var webSocket = await HttpContext.WebSockets.AcceptWebSocketAsync();
		var buffer = new byte[1024];

		notificationWebSocketService.RegisterConnection(GetCurrentUserId(), webSocket);
		while (webSocket.State == WebSocketState.Open)
		{
			var result = await webSocket.ReceiveAsync(buffer, ct);
			if (result.MessageType == WebSocketMessageType.Close)
				await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", ct);
		}

		notificationWebSocketService.RemoveConnection(GetCurrentUserId());
		return Empty;
	}

	[HttpGet("users/{userId:int}/recent_activity")]
	public async Task<IActionResult> GetRecentActivity(
		int userId,
		[FromQuery] int limit = 50,
		[FromQuery] int offset = 0
	)
	{
		var recents = await db
			.RecentActivities.AsNoTracking()
			.Where(r => r.UserId == userId)
			.Include(r => r.User)
			.Include(r => r.Beatmap)
				.ThenInclude(b => b.Beatmapset)
			.OrderByDescending(r => r.CreatedAt)
			.Skip(offset)
			.Take(limit)
			.ToListAsync();

		return BanchoJsonResult(recents.Select(BanchoRecentActivity.FromEntity).ToList());
	}

	[HttpGet("users/{userId:int}/beatmapsets/{type}")]
	public IActionResult GetUserBeatmapsets(
		int userId,
		string type,
		[FromQuery] int limit = 5,
		[FromQuery] int offset = 0
	)
	{
		if (type != "favourite" && type != "most_played")
			return Ok(Array.Empty<object>());

		if (type == "favourite")
		{
			var favouriteBeatmapsets = db
				.UserFavouriteBeatmapSets.AsNoTracking()
				.Where(f => f.UserId == userId)
				.Include(f => f.BeatmapSet)
					.ThenInclude(b => b.Beatmaps)
				.OrderByDescending(f => f.CreatedAt)
				.Select(f => BanchoBeatmapSet.FromEntity(f.BeatmapSet, true, true))
				.Skip(offset)
				.Take(limit)
				.ToArray();

			return BanchoJsonResult(favouriteBeatmapsets);
		}

		if (type == "most_played")
		{
			var mostPlayedBeatmapsets = db
				.Scores.AsNoTracking()
				.Where(s => s.UserId == userId)
				.GroupBy(s => s.BeatmapId)
				.Select(g => new { BeatmapId = g.Key, Count = g.Count() })
				.OrderByDescending(x => x.Count)
				.Skip(offset)
				.Take(limit)
				.ToArray();

			var beatmapIds = mostPlayedBeatmapsets.Select(x => x.BeatmapId).ToArray();

			var beatmaps = db
				.Beatmaps.AsNoTracking()
				.Where(b => beatmapIds.Contains(b.Id))
				.Include(b => b.Beatmapset)
				.ToList();

			var response = mostPlayedBeatmapsets
				.Select(x =>
				{
					var beatmap = beatmaps.FirstOrDefault(b => b.Id == x.BeatmapId);
					if (beatmap is null)
						return null;

					return new
					{
						BeatmapId = beatmap.Id,
						Count = x.Count,
						Beatmap = BanchoBeatmap.FromEntity(beatmap, true),
						Beatmapset = BanchoBeatmapSet.FromEntity(beatmap.Beatmapset, false),
					};
				})
				.Where(x => x is not null)
				.ToArray();

			return BanchoJsonResult(response);
		}

		return Ok(Array.Empty<object>());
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
			includeFails is "1"
			|| string.Equals(includeFails, "true", StringComparison.OrdinalIgnoreCase);

		List<Score> scores = type.ToLowerInvariant() switch
		{
			"best" => await GetBestScoresAsync(userId, rulesetId, offset, limit, ct),
			"recent" => await GetRecentScoresAsync(userId, rulesetId, withFails, offset, limit, ct),
			"firsts" => await GetFirstPlaceScoresAsync(userId, rulesetId, offset, limit, ct),
			_ => [],
		};

		return BanchoJsonResult(scores.Select(s => BanchoScore.FromEntity(s)).ToList());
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
		var eligible = db.Scores.Where(s =>
			s.UserId == userId && s.RulesetId == rulesetId && s.Passed && s.PP > 0
		);

		var bestIds = eligible
			.Select(s => s.BeatmapId)
			.Distinct()
			.Select(beatmapId =>
				eligible
					.Where(s => s.BeatmapId == beatmapId && s.IsRanked)
					.OrderByDescending(s => s.PP)
					.ThenByDescending(s => s.TotalScore)
					.ThenBy(s => s.Id)
					.Select(s => s.Id)
					.First()
			);

		return ScoreDetails()
			.Where(s => bestIds.Contains(s.Id))
			.OrderByDescending(s => s.PP)
			.ThenByDescending(s => s.TotalScore)
			.ThenBy(s => s.Id)
			.Skip(offset)
			.Take(limit)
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
		var query = ScoreDetails()
			.Where(s =>
				s.UserId == userId
				&& s.RulesetId == rulesetId
				&& s.EndedAt >= DateTimeOffset.UtcNow.AddDays(-1)
			);

		if (!includeFails)
			query = query.Where(s => s.Passed);

		return query
			.OrderByDescending(s => s.EndedAt)
			.ThenByDescending(s => s.Id)
			.Skip(offset)
			.Take(limit)
			.ToListAsync(ct);
	}

	private Task<List<long>> GetFirstPlaceScoreIdsAsync(
		int userId,
		int rulesetId,
		CancellationToken ct
	)
	{
		var passedInMode = db.Scores.Where(s => s.RulesetId == rulesetId && s.Passed);

		var firstPlaceIds = passedInMode
			.Where(s => s.UserId == userId && s.IsRanked)
			.Select(s => s.BeatmapId)
			.Distinct()
			.Select(beatmapId =>
				passedInMode
					.Where(s => s.BeatmapId == beatmapId)
					.OrderByDescending(s => s.TotalScore)
					.ThenBy(s => s.Id)
					.Select(s => new { s.Id, s.UserId })
					.First()
			)
			.Where(top => top.UserId == userId)
			.Select(top => top.Id);

		return firstPlaceIds.ToListAsync(ct);
	}

	private async Task<List<Score>> GetFirstPlaceScoresAsync(
		int userId,
		int rulesetId,
		int offset,
		int limit,
		CancellationToken ct
	)
	{
		var firstPlaceIds = await GetFirstPlaceScoreIdsAsync(userId, rulesetId, ct);

		return await ScoreDetails()
			.Where(s => firstPlaceIds.Contains(s.Id))
			.OrderByDescending(s => s.EndedAt)
			.ThenByDescending(s => s.Id)
			.Skip(offset)
			.Take(limit)
			.ToListAsync(ct);
	}

	[Authorize]
	[HttpGet("me/beatmapset-favourites")]
	public async Task<IActionResult> GetMyFavouriteBeatmapsets(CancellationToken ct)
	{
		int userId = GetCurrentUserId();

		var favouriteBeatmapsets = await db
			.UserFavouriteBeatmapSets.AsNoTracking()
			.Where(f => f.UserId == userId)
			.OrderByDescending(f => f.CreatedAt)
			.Select(f => f.BeatmapSetId)
			.ToListAsync(ct);

		return BanchoJsonResult(new { BeatmapsetIds = favouriteBeatmapsets });
	}
}
