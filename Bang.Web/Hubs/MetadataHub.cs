using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using osu.Game.Online.Metadata;
using osu.Game.Online.Multiplayer;
using osu.Game.Users;

namespace Bang.Web.Hubs;

[Authorize]
public class MetadataHub(
	PlayerStatusService playerStatusService,
	BangDbContext db,
	MultiplayerRoomService multiplayerRoomService,
	DailyChallengeService dailyChallengeService
) : Hub<IMetadataClient>, IMetadataServer
{
	private int CurrentUserId => int.Parse(Context.UserIdentifier!);

	private async Task BroadcastUserPresenceUpdate(int userId, UserPresence? presence)
	{
		await Clients.Group("presence").UserPresenceUpdated(userId, presence);

		var friends = await db
			.Relationships.AsNoTracking()
			.Where(r => r.TargetId == userId && r.Type == RelationshipType.Friend)
			.Select(r => r.UserId.ToString())
			.ToListAsync();

		if (friends.Count > 0)
			await Clients.Users(friends).FriendPresenceUpdated(userId, presence);
	}

	private async Task SendFriendPresencesAsync()
	{
		var friendIds = await db
			.Relationships.AsNoTracking()
			.Where(r => r.UserId == CurrentUserId && r.Type == RelationshipType.Friend)
			.Select(r => r.TargetId)
			.ToListAsync();

		foreach (var friendId in friendIds)
		{
			var presence = playerStatusService.GetUserPresence(friendId);
			if (presence is { Status: not UserStatus.Offline })
				await Clients.Caller.FriendPresenceUpdated(friendId, presence.Value);
			else
				await Clients.Caller.FriendPresenceUpdated(friendId, null);
		}
	}

	public override async Task OnConnectedAsync()
	{
		await base.OnConnectedAsync();

		if (!playerStatusService.GetUserPresence(CurrentUserId).HasValue)
		{
			var initial = new UserPresence { Status = UserStatus.Online, Activity = null };
			playerStatusService.UpdateUserPresence(CurrentUserId, initial);
			await BroadcastUserPresenceUpdate(CurrentUserId, initial);
		}

		await SendFriendPresencesAsync();

		var roomEntry = await dailyChallengeService.GetCurrentChallengeAsync(
			Context.ConnectionAborted
		);

		if (roomEntry is not null)
		{
			await Clients.Caller.DailyChallengeUpdated(
				new DailyChallengeInfo() { RoomID = roomEntry.Room.RoomID }
			);
		}
	}

	public Task<BeatmapUpdates> GetChangesSince(int queueId) =>
		Task.FromResult(new BeatmapUpdates([], queueId));

	public Task UpdateActivity(UserActivity? activity)
	{
		var presence = playerStatusService.GetUserPresence(CurrentUserId);
		if (!presence.HasValue)
		{
			var newPresence = new UserPresence { Status = UserStatus.Online, Activity = activity };
			playerStatusService.UpdateUserPresence(CurrentUserId, newPresence);
			return BroadcastUserPresenceUpdate(CurrentUserId, newPresence);
		}

		presence = presence.Value with { Activity = activity };
		playerStatusService.UpdateUserPresence(CurrentUserId, presence.Value);

		if (presence.Value.Status == UserStatus.Offline)
			return BroadcastUserPresenceUpdate(CurrentUserId, null);

		return BroadcastUserPresenceUpdate(CurrentUserId, presence.Value);
	}

	public Task UpdateStatus(UserStatus? status)
	{
		var presence = playerStatusService.GetUserPresence(CurrentUserId);
		if (!presence.HasValue)
		{
			var newPresence = new UserPresence
			{
				Status = status ?? UserStatus.Online,
				Activity = null,
			};
			playerStatusService.UpdateUserPresence(CurrentUserId, newPresence);

			if (newPresence.Status == UserStatus.Offline)
				return BroadcastUserPresenceUpdate(CurrentUserId, null);

			return BroadcastUserPresenceUpdate(CurrentUserId, newPresence);
		}

		presence = presence.Value with { Status = status ?? UserStatus.Online };
		playerStatusService.UpdateUserPresence(CurrentUserId, presence.Value);

		if (presence.Value.Status == UserStatus.Offline)
			return BroadcastUserPresenceUpdate(CurrentUserId, null);

		return BroadcastUserPresenceUpdate(CurrentUserId, presence.Value);
	}

	public async Task BeginWatchingUserPresence()
	{
		await Groups.AddToGroupAsync(Context.ConnectionId, "presence");

		var presences = playerStatusService.GetAllUserPresences();
		foreach (var (userId, presence) in presences)
		{
			if (presence.Status == UserStatus.Offline)
				continue;

			await Clients.Caller.UserPresenceUpdated(userId, presence);
		}
	}

	public Task EndWatchingUserPresence()
	{
		return Groups.RemoveFromGroupAsync(Context.ConnectionId, "presence");
	}

	public async Task<MultiplayerPlaylistItemStats[]> BeginWatchingMultiplayerRoom(long id)
	{
		var entry = multiplayerRoomService.GetRoomById(id);
		if (entry is null)
			return [];

		await Groups.AddToGroupAsync(Context.ConnectionId, $"multiplayer-room:{id}");

		var statsList = new List<MultiplayerPlaylistItemStats>();

		foreach (var item in entry.Room.Playlist)
		{
			var scoreIds = entry.GetPlaylistScoreIds(item.ID);
			var stats = new MultiplayerPlaylistItemStats { PlaylistItemID = item.ID };

			if (scoreIds.Length > 0)
			{
				var scores = await db
					.Scores.AsNoTracking()
					.Where(s => scoreIds.Contains(s.Id) && s.Passed)
					.Select(s => new { s.Id, s.TotalScore })
					.ToListAsync();

				foreach (var score in scores)
				{
					int bin = Math.Clamp(
						(int)(score.TotalScore / 100_000),
						0,
						MultiplayerPlaylistItemStats.TOTAL_SCORE_DISTRIBUTION_BINS - 1
					);
					stats.TotalScoreDistribution[bin]++;
					stats.CumulativeScore += score.TotalScore;
					if ((ulong)score.Id > stats.LastProcessedScoreID)
						stats.LastProcessedScoreID = (ulong)score.Id;
				}
			}

			statsList.Add(stats);
		}

		return statsList.ToArray();
	}

	public Task EndWatchingMultiplayerRoom(long id) =>
		Groups.RemoveFromGroupAsync(Context.ConnectionId, $"multiplayer-room:{id}");

	public Task RefreshFriends() => SendFriendPresencesAsync();

	public override async Task OnDisconnectedAsync(Exception? exception)
	{
		playerStatusService.RemoveUserPresence(CurrentUserId);
		await BroadcastUserPresenceUpdate(CurrentUserId, null);
		await base.OnDisconnectedAsync(exception);
	}
}
