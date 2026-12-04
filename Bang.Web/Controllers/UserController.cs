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
}
