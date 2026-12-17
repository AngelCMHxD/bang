using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Hubs;
using Bang.Web.Mapping.BanchoAPI;
using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using osu.Game.Online.Metadata;
using osu.Game.Online.Multiplayer;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/rooms")]
public class RoomController(
	MultiplayerRoomService multiplayerRoomService,
	BangDbContext db,
	ScoreSubmissionService scoreSubmissionService,
	IHubContext<MetadataHub, IMetadataClient> metadataHub,
	DailyChallengeService dailyChallengeService
) : ControllerBase
{
	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	[HttpGet]
	public async Task<IActionResult> GetRooms([FromQuery] string? category, CancellationToken ct)
	{
		if (
			category is not null
			&& category.Equals("daily_challenge", StringComparison.OrdinalIgnoreCase)
		)
		{
			var roomEntry = await dailyChallengeService.GetCurrentChallengeAsync(ct);

			if (roomEntry is null)
				return NotFound(new { error = "No active daily challenge" });

			var dailyMapped = await MapRoomsAsync([roomEntry], ct);
			return BanchoJsonResult(dailyMapped);
		}

		var rooms = multiplayerRoomService.GetAllRooms();
		rooms = rooms.Where(r => r.Category != "daily_challenge").ToList();
		var mapped = await MapRoomsAsync(rooms, ct);
		return BanchoJsonResult(mapped);
	}

	[HttpGet("{roomId:long}")]
	public async Task<IActionResult> GetRoom(long roomId, CancellationToken ct)
	{
		var entry = multiplayerRoomService.GetRoomById(roomId);
		if (entry is null)
			return NotFound();

		var mapped = await MapRoomsAsync([entry], ct);
		return BanchoJsonResult(mapped[0]);
	}

	private async Task<BanchoRoom[]> MapRoomsAsync(
		IReadOnlyCollection<RoomEntry> entries,
		CancellationToken ct
	)
	{
		if (entries.Count == 0)
			return [];

		var userIds = new HashSet<int>();
		var beatmapIds = new HashSet<int>();

		foreach (var entry in entries)
		{
			if (entry.Room.Host is not null)
				userIds.Add(entry.Room.Host.UserID);

			foreach (var user in entry.Room.Users)
				userIds.Add(user.UserID);

			foreach (var item in entry.Room.Playlist)
				beatmapIds.Add(item.BeatmapID);
		}

		var users = await db
			.Users.AsNoTracking()
			.Where(u => userIds.Contains(u.Id))
			.ToDictionaryAsync(u => u.Id, ct);

		var beatmaps = await db
			.Beatmaps.AsNoTracking()
			.Include(b => b.Beatmapset)
			.Where(b => beatmapIds.Contains(b.Id))
			.ToDictionaryAsync(b => b.Id, ct);

		return entries.Select(e => BanchoRoom.FromEntry(e, users, beatmaps)).ToArray();
	}

	[Authorize]
	[HttpPost("{roomId:long}/playlist/{playlistItemId:long}/scores")]
	public async Task<IActionResult> IssueScoreToken(
		long roomId,
		long playlistItemId,
		[FromForm(Name = "ruleset_id")] int rulesetId,
		[FromForm(Name = "beatmap_id")] int beatmapId,
		[FromForm(Name = "beatmap_hash")] string? beatmapHash,
		[FromForm(Name = "version_hash")] string? versionHash,
		CancellationToken ct
	)
	{
		int userId = GetCurrentUserId();

		var roomEntry = await GetRoomOrDailyChallengeAsync(roomId, ct);

		if (roomEntry is null)
			return NotFound(new { error = "Room not found" });

		var playlistItem = roomEntry.Room.Playlist.FirstOrDefault(p => p.ID == playlistItemId);
		if (playlistItem is null)
			return NotFound(new { error = "Playlist item not found" });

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

		return Content(
			JsonSerializer.Serialize(new { id = scoreToken.Id }, BanchoJson.Options),
			"application/json"
		);
	}

	[Authorize]
	[HttpPut("{roomId:long}/playlist/{playlistItemId:long}/scores/{tokenId:long}")]
	public async Task<IActionResult> SubmitMultiplayerScore(
		long roomId,
		long playlistItemId,
		long tokenId,
		CancellationToken ct
	)
	{
		var roomEntry = await GetRoomOrDailyChallengeAsync(roomId, ct);

		if (roomEntry is null)
			return NotFound(new { error = "Room not found" });

		var playlistItem = roomEntry.Room.Playlist.FirstOrDefault(p => p.ID == playlistItemId);
		if (playlistItem is null)
			return NotFound(new { error = "Playlist item not found" });

		SubmitSoloScoreRequest? req = await JsonSerializer.DeserializeAsync<SubmitSoloScoreRequest>(
			Request.Body,
			BanchoJson.Options,
			ct
		);

		int userId = GetCurrentUserId();
		long? savedScoreId = null;

		var result = await scoreSubmissionService.SubmitScore(
			userId,
			req,
			null, // this makes SubmitScore query the id from the token instead. makes custom rulesets and diffs work
			tokenId,
			ct,
			onScoreSaved: scoreId =>
			{
				savedScoreId = scoreId;
				roomEntry.AddPlaylistScore(playlistItemId, scoreId);
			}
		);

		if (savedScoreId.HasValue && req is { Passed: true })
		{
			await metadataHub
				.Clients.Group($"multiplayer-room:{roomId}")
				.MultiplayerRoomScoreSet(
					new MultiplayerRoomScoreSetEvent
					{
						RoomID = roomId,
						PlaylistItemID = playlistItemId,
						ScoreID = savedScoreId.Value,
						UserID = userId,
						TotalScore = req.TotalScore,
						NewRank = null,
					}
				);

			// TODO: check this...? this can probably be improved, or maybe has a weird edge case where it doesn't work properly, but for now this... seems fine
			if (roomEntry.Category == "daily_challenge")
			{
				var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
				var now = DateTimeOffset.UtcNow;
				var today = DateOnly.FromDateTime(now.UtcDateTime);

				if (user is not null)
				{
					if (
						user.DailyChallengeLastUpdate is null
						|| DateOnly
							.FromDateTime(user.DailyChallengeLastUpdate.Value.UtcDateTime)
							.AddDays(1) < today
					)
					{
						user.DailyChallengeCurrentDailyStreak = 1;
						user.DailyChallengePlaycount += 1;
					}
					else if (
						DateOnly
							.FromDateTime(user.DailyChallengeLastUpdate.Value.UtcDateTime)
							.AddDays(1) == today
					)
					{
						user.DailyChallengeCurrentDailyStreak += 1;
						user.DailyChallengePlaycount += 1;
					}

					if (user.DailyChallengeLastWeeklyStreak is null)
					{
						user.DailyChallengeCurrentWeeklyStreak = 1;
						user.DailyChallengeLastWeeklyStreak = now;
					}
					else
					{
						var lastDate = DateOnly.FromDateTime(
							user.DailyChallengeLastWeeklyStreak.Value.UtcDateTime
						);
						var lastYear = ISOWeek.GetYear(lastDate);
						var lastWeek = ISOWeek.GetWeekOfYear(lastDate);

						var prevWeekDate = today.AddDays(-7);

						if (
							ISOWeek.GetYear(prevWeekDate) == lastYear
							&& ISOWeek.GetWeekOfYear(prevWeekDate) == lastWeek
						)
						{
							user.DailyChallengeCurrentWeeklyStreak += 1;
							user.DailyChallengeLastWeeklyStreak = now;
						}
						else if (
							ISOWeek.GetYear(today) != lastYear
							|| ISOWeek.GetWeekOfYear(today) != lastWeek
						)
						{
							user.DailyChallengeCurrentWeeklyStreak = 1;
							user.DailyChallengeLastWeeklyStreak = now;
						}
					}

					user.DailyChallengeBestDailyStreak = Math.Max(
						user.DailyChallengeBestDailyStreak,
						user.DailyChallengeCurrentDailyStreak
					);

					user.DailyChallengeBestWeeklyStreak = Math.Max(
						user.DailyChallengeBestWeeklyStreak,
						user.DailyChallengeCurrentWeeklyStreak
					);

					user.DailyChallengeLastUpdate = now;
					await db.SaveChangesAsync(ct);
				}
			}
		}

		return result;
	}

	[HttpGet("{roomId:long}/playlist/{playlistItemId:long}/scores")]
	public async Task<IActionResult> GetScores(
		long roomId,
		long playlistItemId,
		CancellationToken ct
	)
	{
		var roomEntry = await GetRoomOrDailyChallengeAsync(roomId, ct);

		if (roomEntry is null)
			return NotFound(new { error = "Room not found" });

		var playlistItem = roomEntry.Room.Playlist.FirstOrDefault(p => p.ID == playlistItemId);
		if (playlistItem is null)
			return NotFound(new { error = "Playlist item not found" });

		var scoreIds = roomEntry.GetPlaylistScoreIds(playlistItemId);

		var scores = await db
			.Scores.AsNoTracking()
			.Include(s => s.User)
			.Include(s => s.Beatmap)
				.ThenInclude(b => b.Beatmapset)
			.Where(s => scoreIds.Contains(s.Id))
			.OrderByDescending(s => s.TotalScore)
			.ThenBy(s => s.Id)
			.ToListAsync(ct);

		if (roomEntry.Room.Settings.MatchType == osu.Game.Online.Rooms.MatchType.Playlists)
			scores = scores
				.Where(s => s.Passed)
				.GroupBy(s => s.UserId)
				.Select(g => g.First())
				.ToList();

		var userId = User.Identity?.IsAuthenticated == true ? GetCurrentUserId() : -1;
		var userScore = scores.FirstOrDefault(s => s.UserId == userId);
		var mappedUserScore = userScore is not null
			? BanchoScore.FromEntity(userScore, scores.IndexOf(userScore) + 1)
			: null;

		return BanchoJsonResult(
			new
			{
				Scores = scores
					.Select(s => BanchoScore.FromEntity(s, scores.IndexOf(s) + 1))
					.ToList(),
				Total = scores.Count,
				UserScore = mappedUserScore,
			}
		);
	}

	[Authorize]
	[HttpPut("{roomId:long}/users/{userId:int}")]
	public async Task<IActionResult> JoinRoom(long roomId, int userId, CancellationToken ct)
	{
		var currentUserId = GetCurrentUserId();

		if (userId != currentUserId)
			return Forbid();

		var entry = await GetRoomOrDailyChallengeAsync(roomId, ct);

		if (entry is null)
			return NotFound();

		await entry.Lock.WaitAsync();
		try
		{
			var userInChannel = await db.ChatChannelUsers.AnyAsync(
				c => c.UserId == userId && c.ChannelId == entry.Room.ChannelID,
				ct
			);

			if (entry.Room.ChannelID > 0 && !userInChannel)
			{
				await db.ChatChannelUsers.AddAsync(
					new ChatChannelUser { UserId = userId, ChannelId = entry.Room.ChannelID },
					ct
				);

				await db.SaveChangesAsync(ct);
			}

			if (entry.Room.Users.Any(u => u.UserID == userId))
				return Ok();

			var newMultiUser = new MultiplayerRoomUser(userId);
			entry.Room.Users.Add(newMultiUser);

			var userIds = entry.Room.Users.Select(u => u.UserID).ToList();
			var beatmapIds = entry.Room.Playlist.Select(p => p.BeatmapID).ToList();

			var users = await db
				.Users.AsNoTracking()
				.Where(u => userIds.Contains(u.Id))
				.ToDictionaryAsync(u => u.Id, ct);

			var beatmaps = await db
				.Beatmaps.AsNoTracking()
				.Include(b => b.Beatmapset)
				.Where(b => beatmapIds.Contains(b.Id))
				.ToDictionaryAsync(b => b.Id, ct);

			return BanchoJsonResult(BanchoRoom.FromEntry(entry, users, beatmaps));
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	[Authorize]
	[HttpDelete("{roomId:long}/users/{userId:int}")]
	public IActionResult LeaveRoom(long roomId, int userId, CancellationToken ct)
	{
		var currentUserId = GetCurrentUserId();

		if (userId != currentUserId)
			return Forbid();

		return NoContent();
	}

	[Authorize]
	[HttpGet("{roomId:long}/leaderboard")]
	public async Task<IActionResult> GetRoomLeaderboard(long roomId, CancellationToken ct)
	{
		var entry = await GetRoomOrDailyChallengeAsync(roomId, ct);

		if (entry is null)
			return NotFound();

		var scoreIds = entry
			.Room.Playlist.SelectMany(p => entry.GetPlaylistScoreIds(p.ID))
			.ToList();

		var scores = await db
			.Scores.AsNoTracking()
			.Include(s => s.User)
			.Include(s => s.Beatmap)
				.ThenInclude(b => b.Beatmapset)
			.Where(s => scoreIds.Contains(s.Id))
			.OrderByDescending(s => s.TotalScore)
			.ThenBy(s => s.Id)
			.ToListAsync(ct);

		var grouped = scores
			.GroupBy(s => s.UserId)
			.Select(g =>
			{
				var passed = g.Where(s => s.Passed).ToList();
				var best = (passed.Count > 0 ? passed : g.ToList())
					.OrderByDescending(s => s.TotalScore)
					.First();

				return new
				{
					UserId = g.Key,
					RoomId = roomId,
					Attempts = g.Count(),
					Completed = passed.Select(s => s.BeatmapId).Distinct().Count(),
					TotalScore = best.TotalScore,
					Accuracy = best.Accuracy,
					Pp = best.PP,
					User = BanchoUser.FromEntity(best.User),
				};
			})
			.OrderByDescending(x => x.TotalScore)
			.Select(
				(x, i) =>
					new
					{
						x.UserId,
						x.RoomId,
						Position = i + 1,
						x.Attempts,
						x.Completed,
						x.TotalScore,
						x.Accuracy,
						x.Pp,
						x.User,
					}
			)
			.ToArray();

		int currentUserId = GetCurrentUserId();
		var userScore = grouped.FirstOrDefault(x => x.UserId == currentUserId);

		return BanchoJsonResult(new { Leaderboard = grouped, UserScore = userScore });
	}

	private async Task<RoomEntry?> GetRoomOrDailyChallengeAsync(long roomId, CancellationToken ct)
	{
		var roomEntry = multiplayerRoomService.GetRoomById(roomId);
		if (roomEntry is not null)
			return roomEntry;

		await dailyChallengeService.GetCurrentChallengeAsync(ct);
		return multiplayerRoomService.GetRoomById(roomId);
	}

	private int GetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!;
		return int.Parse(id);
	}
}
