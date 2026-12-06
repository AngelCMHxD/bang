using System.Security.Claims;
using Bang.Database;
using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using osu.Game.Online.Metadata;
using osu.Game.Users;

namespace Bang.Web.Hubs;

[Authorize]
public class MetadataHub(BangDbContext db, PlayerStatusService playerStatusService)
	: Hub<IMetadataClient>,
		IMetadataServer
{
	private int CurrentUserId => int.Parse(Context.UserIdentifier!);

	public Task<BeatmapUpdates> GetChangesSince(int queueId)
	{
		throw new NotImplementedException();
	}

	public Task UpdateActivity(UserActivity? activity)
	{
		var presence = playerStatusService.GetUserPresence(CurrentUserId);
		if (!presence.HasValue)
		{
			var newPresence = new UserPresence { Status = UserStatus.Online, Activity = activity };
			playerStatusService.UpdateUserPresence(CurrentUserId, newPresence);
			return Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, newPresence);
		}
		;

		presence = presence.Value with { Activity = activity };
		playerStatusService.UpdateUserPresence(CurrentUserId, presence.Value);

		if (presence.Value.Status == UserStatus.Offline)
			return Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, null);

		return Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, presence.Value);
	}

	public Task UpdateStatus(UserStatus? status)
	{
		var presence = playerStatusService.GetUserPresence(CurrentUserId);
		if (!presence.HasValue)
		{
			var newPresence = new UserPresence
			{
				Status = status ?? UserStatus.Offline,
				Activity = null,
			};
			playerStatusService.UpdateUserPresence(CurrentUserId, newPresence);

			if (newPresence.Status == UserStatus.Offline)
				return Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, null);

			return Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, newPresence);
		}

		presence = presence.Value with { Status = status };
		playerStatusService.UpdateUserPresence(CurrentUserId, presence.Value);

		if (presence.Value.Status == UserStatus.Offline)
			return Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, null);

		return Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, presence.Value);
	}

	public async Task BeginWatchingUserPresence()
	{
		await Groups.AddToGroupAsync(Context.ConnectionId, $"presence");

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
		return Groups.RemoveFromGroupAsync(Context.ConnectionId, $"presence");
	}

	public Task<MultiplayerPlaylistItemStats[]> BeginWatchingMultiplayerRoom(long id) =>
		Task.FromResult(Array.Empty<MultiplayerPlaylistItemStats>());

	public Task EndWatchingMultiplayerRoom(long id) => Task.CompletedTask;

	public Task RefreshFriends() => Task.CompletedTask;

	public override async Task OnDisconnectedAsync(Exception? exception)
	{
		playerStatusService.RemoveUserPresence(CurrentUserId);
		await Clients.Groups("presence").UserPresenceUpdated(CurrentUserId, null);
		await base.OnDisconnectedAsync(exception);
	}
}
