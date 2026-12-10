using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.Matchmaking;
using osu.Game.Online.Matchmaking.Requests;
using osu.Game.Online.Matchmaking.Responses;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Multiplayer.Countdown;
using osu.Game.Online.Multiplayer.MatchTypes.RankedPlay;
using osu.Game.Online.Multiplayer.MatchTypes.TeamVersus;
using osu.Game.Online.RankedPlay;
using osu.Game.Online.Rooms;
using MatchType = osu.Game.Online.Rooms.MatchType;

namespace Bang.Web.Hubs;

[Authorize]
public class MultiplayerHub(
	MultiplayerRoomService multiplayerRoomService,
	BangDbContext db,
	IHubContext<MultiplayerHub, IMultiplayerClient> hubContext
) : Hub<IMultiplayerClient>, IMultiplayerServer, IMatchmakingServer, IRankedPlayServer
{
	public async Task LeaveRoom()
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			return;

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
		{
			multiplayerRoomService.UntrackUser(userId);
			return;
		}

		await entry.Lock.WaitAsync();
		try
		{
			var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId);

			if (user is null)
				return;

			entry.Room.Users.Remove(user);
			multiplayerRoomService.UntrackUser(userId);

			await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"room:{entry.Room.RoomID}");
			await Clients.OthersInGroup($"room:{entry.Room.RoomID}").UserLeft(user);

			if (entry.Room.Users.Count == 0)
			{
				var success = multiplayerRoomService.TryRemoveRoom(entry.Room.RoomID);

				if (success)
				{
					await db
						.ChatChannels.Where(c => c.Id == entry.Room.ChannelID)
						.ExecuteDeleteAsync();
				}
			}
			else if (entry.Room.Host != null && entry.Room.Host.UserID == userId)
			{
				var newHost = entry.Room.Users.First();
				entry.Room.Host = newHost;
				await Clients
					.OthersInGroup($"room:{entry.Room.RoomID}")
					.HostChanged(newHost.UserID);
			}

			await db
				.ChatChannelUsers.Where(cu =>
					cu.UserId == userId && cu.ChannelId == entry.Room.ChannelID
				)
				.ExecuteDeleteAsync();

			await CheckMatchFinished(entry);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public override async Task OnDisconnectedAsync(Exception? exception)
	{
		await LeaveRoom();
		await base.OnDisconnectedAsync(exception);
	}

	public async Task TransferHost(int targetUserId)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();

		try
		{
			if (entry.Room.Host?.UserID != userId)
				throw new InvalidStateException("Only the host can transfer host status");

			if (entry.Room.Users.All(u => u.UserID != targetUserId))
				throw new InvalidStateException("Target user is not in the room");

			entry.Room.Host = entry.Room.Users.FirstOrDefault(u => u.UserID == targetUserId);

			await Clients.Group($"room:{entry.Room.RoomID}").HostChanged(targetUserId);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task KickUser(int targetUserId)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			if (entry.Room.Host?.UserID != userId)
				throw new InvalidStateException("Only the host can kick users");

			if (entry.Room.Users.All(u => u.UserID != targetUserId))
				throw new InvalidStateException("Target user is not in the room");

			var kickedUser = entry.Room.Users.First(u => u.UserID == targetUserId);
			entry.Room.Users.Remove(kickedUser);
			multiplayerRoomService.UntrackUser(targetUserId);

			await db
				.ChatChannelUsers.Where(cu =>
					cu.UserId == targetUserId && cu.ChannelId == entry.Room.ChannelID
				)
				.ExecuteDeleteAsync();

			await Clients.Group($"room:{entry.Room.RoomID}").UserKicked(kickedUser);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task ChangeSettings(MultiplayerRoomSettings settings)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			if (entry.Room.Host?.UserID != userId)
				throw new InvalidStateException("Only the host can change room settings");

			var oldSettings = entry.Room.Settings;

			settings.PlaylistItemId = entry.Room.Settings.PlaylistItemId;
			entry.Room.Settings = settings;

			if (oldSettings.MatchType == settings.MatchType)
			{
				await Clients.Group($"room:{entry.Room.RoomID}").SettingsChanged(settings);
				return;
			}

			if (settings.MatchType == MatchType.TeamVersus)
			{
				entry.Room.MatchState = TeamVersusRoomState.CreateDefault();

				await Clients
					.Group($"room:{entry.Room.RoomID}")
					.MatchRoomStateChanged(entry.Room.MatchState);

				var alternate = false;
				foreach (var user in entry.Room.Users)
				{
					user.MatchState = new TeamVersusUserState { TeamID = alternate ? 0 : 1 };

					await Clients
						.Group($"room:{entry.Room.RoomID}")
						.MatchUserStateChanged(user.UserID, user.MatchState);
					alternate = !alternate;
				}
			}
			else if (settings.MatchType == MatchType.HeadToHead)
			{
				entry.Room.MatchState = null;

				await Clients.Group($"room:{entry.Room.RoomID}").MatchRoomStateChanged(null);

				foreach (var user in entry.Room.Users)
				{
					user.MatchState = null;
					await Clients
						.Group($"room:{entry.Room.RoomID}")
						.MatchUserStateChanged(user.UserID, null);
				}
			}

			await Clients.Group($"room:{entry.Room.RoomID}").SettingsChanged(settings);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	private async Task CheckMatchFinished(RoomEntry roomEntry)
	{
		if (
			roomEntry.Room.State != MultiplayerRoomState.Playing
			&& roomEntry.Room.State != MultiplayerRoomState.WaitingForLoad
		)
			return;

		var usersPlaying = roomEntry
			.Room.Users.Where(u => u.State == MultiplayerUserState.Playing)
			.ToList();
		var usersLoaded = roomEntry
			.Room.Users.Where(u => u.State == MultiplayerUserState.Loaded)
			.ToList();
		var usersWaitingForLoad = roomEntry
			.Room.Users.Where(u => u.State == MultiplayerUserState.WaitingForLoad)
			.ToList();

		if (usersPlaying.Count != 0 || usersLoaded.Count != 0 || usersWaitingForLoad.Count != 0)
			return;

		roomEntry.Room.State = MultiplayerRoomState.Open;
		await Clients
			.Group($"room:{roomEntry.Room.RoomID}")
			.RoomStateChanged(MultiplayerRoomState.Open);

		foreach (var user in roomEntry.Room.Users)
		{
			if (user.State != MultiplayerUserState.FinishedPlay)
				continue;

			user.State = MultiplayerUserState.Results;
			await Clients
				.Group($"room:{roomEntry.Room.RoomID}")
				.UserStateChanged(user.UserID, MultiplayerUserState.Results);
		}

		await Clients.Group($"room:{roomEntry.Room.RoomID}").ResultsReady();

		var currentItem = roomEntry.Room.Playlist.FirstOrDefault(p =>
			p.ID == roomEntry.Room.Settings.PlaylistItemId
		);

		if (currentItem is not null && !currentItem.Expired)
		{
			currentItem.Expired = true;
			currentItem.PlayedAt = DateTimeOffset.UtcNow;
			await Clients.Group($"room:{roomEntry.Room.RoomID}").PlaylistItemChanged(currentItem);
		}

		var nextItem = roomEntry.Room.Playlist.FirstOrDefault(p => !p.Expired);
		if (nextItem is not null && nextItem.ID != roomEntry.Room.Settings.PlaylistItemId)
		{
			roomEntry.Room.Settings.PlaylistItemId = nextItem.ID;
			await Clients
				.Group($"room:{roomEntry.Room.RoomID}")
				.SettingsChanged(roomEntry.Room.Settings);
		}
	}

	public async Task ChangeState(MultiplayerUserState newState)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId); // just in case of a race condition

			if (user is null)
				throw new InvalidStateException("User is not in the room");

			user.State = newState;

			await Clients.Group($"room:{entry.Room.RoomID}").UserStateChanged(userId, newState);

			if (entry.Room.State == MultiplayerRoomState.WaitingForLoad)
			{
				if (
					entry.Room.Users.Count(u => u.State == MultiplayerUserState.WaitingForLoad) == 0
				)
				{
					entry.Room.State = MultiplayerRoomState.Playing;
					await Clients
						.Group($"room:{entry.Room.RoomID}")
						.RoomStateChanged(MultiplayerRoomState.Playing);

					foreach (var roomUser in entry.Room.Users)
					{
						if (roomUser.State != MultiplayerUserState.Loaded)
							continue;

						roomUser.State = MultiplayerUserState.Playing;
						await Clients
							.Group($"room:{entry.Room.RoomID}")
							.UserStateChanged(roomUser.UserID, MultiplayerUserState.Playing);
					}

					await Clients.Group($"room:{entry.Room.RoomID}").GameplayStarted();
				}
			}

			await CheckMatchFinished(entry);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task ChangeBeatmapAvailability(BeatmapAvailability newBeatmapAvailability)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();

		try
		{
			var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId); // just in case of a race condition x2

			if (user is null)
				throw new InvalidStateException("User is not in the room");

			user.BeatmapAvailability = newBeatmapAvailability;

			await Clients
				.Group($"room:{entry.Room.RoomID}")
				.UserBeatmapAvailabilityChanged(userId, newBeatmapAvailability);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task ChangeUserStyle(int? beatmapId, int? rulesetId)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId); // just in case of a race condition x3

			if (user is null)
				throw new InvalidStateException("User is not in the room");

			user.BeatmapId = beatmapId;
			user.RulesetId = rulesetId;

			await Clients
				.Group($"room:{entry.Room.RoomID}")
				.UserStyleChanged(userId, beatmapId, rulesetId);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task ChangeUserMods(IEnumerable<APIMod> newMods)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId); // just in case of a race condition x4 lol

			if (user is null)
				throw new InvalidStateException("User is not in the room");

			var apiMods = newMods as APIMod[] ?? newMods.ToArray();
			user.Mods = apiMods;

			await Clients.Group($"room:{entry.Room.RoomID}").UserModsChanged(userId, apiMods);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task SendMatchRequest(MatchUserRequest request)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			switch (request)
			{
				case StartMatchCountdownRequest startCountdown:
					if (entry.Room.Host?.UserID != userId)
						throw new InvalidStateException("Only the host can start the countdown");

					if (entry.Room.State != MultiplayerRoomState.Open)
						throw new InvalidStateException(
							"Countdown can't be started in the current state"
						);

					var multiCountdown = new MatchStartCountdown();
					multiCountdown.ID = entry.NextCountdownId();
					multiCountdown.TimeRemaining = startCountdown.Duration;

					entry.CountdownCancellationTokenSource?.Cancel();
					entry.CountdownCancellationTokenSource?.Dispose();

					var cancellationTokenSource = new CancellationTokenSource();
					entry.CountdownCancellationTokenSource = cancellationTokenSource;

					Task.Run(async () =>
					{
						try
						{
							await Task.Delay(
								startCountdown.Duration,
								cancellationTokenSource.Token
							);
						}
						catch (OperationCanceledException)
						{
							return;
						}

						await entry.Lock.WaitAsync();
						try
						{
							if (entry.Room.State != MultiplayerRoomState.Open)
								return;

							await StartMatchInternal(entry);
						}
						finally
						{
							entry.Lock.Release();
						}
					});

					entry.Room.ActiveCountdowns.Clear();
					entry.Room.ActiveCountdowns.Add(multiCountdown);

					await Clients
						.Group($"room:{entry.Room.RoomID}")
						.MatchEvent(new CountdownStartedEvent(multiCountdown));
					break;

				case StopCountdownRequest stopCountdown:
					if (entry.Room.Host?.UserID != userId)
						throw new InvalidStateException("Only the host can stop the countdown");

					entry.CountdownCancellationTokenSource?.Cancel();
					entry.CountdownCancellationTokenSource?.Dispose();
					entry.CountdownCancellationTokenSource = null;

					var countdownToStop = entry.Room.ActiveCountdowns.FirstOrDefault(c =>
						c.ID == stopCountdown.ID
					);
					if (countdownToStop is null)
						throw new InvalidStateException("Countdown not found");

					entry.Room.ActiveCountdowns.Remove(countdownToStop);
					await Clients
						.Group($"room:{entry.Room.RoomID}")
						.MatchEvent(new CountdownStoppedEvent(stopCountdown.ID));
					break;

				case RollRequest rollRequest:
					var maxRoll = Math.Clamp((int)(rollRequest.Max ?? 100), 2, 100);
					int result = Random.Shared.Next(1, maxRoll + 1);

					await Clients
						.Group($"room:{entry.Room.RoomID}")
						.MatchEvent(
							new RollEvent
							{
								UserID = userId,
								Max = (uint)maxRoll,
								Result = (uint)result,
							}
						);

					break;

				case ChangeTeamRequest changeTeam:
					var allowed =
						entry.Room is
						{
							State: MultiplayerRoomState.Open,
							Settings.MatchType: MatchType.TeamVersus
						};

					if (!allowed)
						throw new InvalidStateException(
							"Changing teams is not allowed in the current state"
						);

					var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId);

					if (user is null)
						throw new InvalidStateException("User is not in the room");

					user.MatchState = new TeamVersusUserState() { TeamID = changeTeam.TeamID };

					await Clients
						.Group($"room:{entry.Room.RoomID}")
						.MatchUserStateChanged(userId, user.MatchState);
					break;
			}
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task StartMatch()
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			if (entry.Room.Host?.UserID != userId)
				throw new InvalidStateException("Only the host can start the match");

			if (entry.Room.State != MultiplayerRoomState.Open)
				throw new InvalidStateException("Match can't be started in the current state");

			var currentPlaylistItem = entry.Room.Playlist.FirstOrDefault(p =>
				p.ID == entry.Room.Settings.PlaylistItemId
			);

			if (currentPlaylistItem is null || currentPlaylistItem.Expired)
				throw new InvalidStateException("Playlist item not found or expired");

			await StartMatchInternal(entry);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	private async Task StartMatchInternal(RoomEntry entry)
	{
		entry.CountdownCancellationTokenSource?.Cancel();
		entry.CountdownCancellationTokenSource?.Dispose();
		entry.CountdownCancellationTokenSource = null;

		foreach (var countdown in entry.Room.ActiveCountdowns)
		{
			await hubContext
				.Clients.Group($"room:{entry.Room.RoomID}")
				.MatchEvent(new CountdownStoppedEvent(countdown.ID));
		}

		entry.Room.ActiveCountdowns.Clear();
		entry.Room.State = MultiplayerRoomState.WaitingForLoad;

		await hubContext
			.Clients.Group($"room:{entry.Room.RoomID}")
			.RoomStateChanged(MultiplayerRoomState.WaitingForLoad);

		foreach (var user in entry.Room.Users)
		{
			bool isReady =
				user.State == MultiplayerUserState.Ready
				|| (
					user.UserID == entry.Room.Host?.UserID
					&& user.State == MultiplayerUserState.Idle
				);

			user.VotedToSkipIntro = false;
			if (!isReady || user.BeatmapAvailability.State != DownloadState.LocallyAvailable)
				continue;

			user.State = MultiplayerUserState.WaitingForLoad;
			await hubContext
				.Clients.Group($"room:{entry.Room.RoomID}")
				.UserStateChanged(user.UserID, MultiplayerUserState.WaitingForLoad);
		}

		await hubContext.Clients.Group($"room:{entry.Room.RoomID}").LoadRequested();
	}

	public async Task AbortMatch()
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			if (entry.Room.Host?.UserID != userId)
				throw new InvalidStateException("Only the host can abort the match");

			if (
				entry.Room.State != MultiplayerRoomState.Playing
				&& entry.Room.State != MultiplayerRoomState.WaitingForLoad
			)
				throw new InvalidStateException("Match can't be aborted in the current state");

			entry.Room.State = MultiplayerRoomState.Open;
			foreach (var user in entry.Room.Users)
			{
				if (
					user.State
					is not (
						MultiplayerUserState.Playing
						or MultiplayerUserState.WaitingForLoad
						or MultiplayerUserState.Loaded
						or MultiplayerUserState.FinishedPlay
					)
				)
					continue;

				user.State = MultiplayerUserState.Idle;
				await Clients
					.Group($"room:{entry.Room.RoomID}")
					.UserStateChanged(user.UserID, MultiplayerUserState.Idle);
			}

			await Clients
				.Group($"room:{entry.Room.RoomID}")
				.RoomStateChanged(MultiplayerRoomState.Open);
			await Clients
				.Group($"room:{entry.Room.RoomID}")
				.GameplayAborted(GameplayAbortReason.HostAbortedTheMatch);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task AbortGameplay()
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId);

			if (user is null)
				throw new InvalidStateException("User is not in the room");

			user.State = MultiplayerUserState.Idle;
			await Clients
				.Group($"room:{entry.Room.RoomID}")
				.UserStateChanged(userId, MultiplayerUserState.Idle);

			await CheckMatchFinished(entry);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task AddPlaylistItem(MultiplayerPlaylistItem item)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();

		try
		{
			if (
				entry.Room.Settings.QueueMode == QueueMode.HostOnly
				&& entry.Room.Host?.UserID != userId
			)
				throw new InvalidStateException("Only the host can add playlist items");

			item.ID = entry.NextPlaylistItemId();
			item.OwnerID = userId;
			entry.Room.Playlist.Add(item);

			await Clients.Group($"room:{entry.Room.RoomID}").PlaylistItemAdded(item);

			var currentItem = entry.Room.Playlist.FirstOrDefault(p =>
				p.ID == entry.Room.Settings.PlaylistItemId
			);
			if (currentItem is null || currentItem.Expired)
			{
				entry.Room.Settings.PlaylistItemId = item.ID;
				await Clients
					.Group($"room:{entry.Room.RoomID}")
					.SettingsChanged(entry.Room.Settings);
			}
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task EditPlaylistItem(MultiplayerPlaylistItem item)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			var playlistItem = entry.Room.Playlist.FirstOrDefault(p => p.ID == item.ID);

			if (playlistItem is null)
				throw new InvalidStateException("Playlist item not found");

			if (playlistItem.OwnerID != userId && entry.Room.Host?.UserID != userId)
				throw new InvalidStateException("User is not the owner of the playlist item");

			item.OwnerID = playlistItem.OwnerID;

			entry.Room.Playlist[entry.Room.Playlist.IndexOf(playlistItem)] = item;
			await Clients.Group($"room:{entry.Room.RoomID}").PlaylistItemChanged(item);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task RemovePlaylistItem(long playlistItemId)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			if (entry.Room.Playlist.Count == 1)
				throw new InvalidStateException("Cannot remove the last playlist item");

			var playlistItem = entry.Room.Playlist.FirstOrDefault(p => p.ID == playlistItemId);

			if (playlistItem is null)
				throw new InvalidStateException("Playlist item not found");

			if (playlistItem.OwnerID != userId && entry.Room.Host?.UserID != userId)
				throw new InvalidStateException("User is not the owner of the playlist item");

			entry.Room.Playlist.Remove(playlistItem);

			if (playlistItemId == entry.Room.Settings.PlaylistItemId)
			{
				entry.Room.Settings.PlaylistItemId = entry
					.Room.Playlist.FirstOrDefault(p => !p.Expired)
					?.ID
					?? 0; // the fallback shouldn't happen though, as we check for count above
				await Clients
					.Group($"room:{entry.Room.RoomID}")
					.SettingsChanged(entry.Room.Settings);
			}

			await Clients.Group($"room:{entry.Room.RoomID}").PlaylistItemRemoved(playlistItemId);
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task VoteToSkipIntro()
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			if (entry.Room.State != MultiplayerRoomState.Playing)
				throw new InvalidStateException("Can't skip intro in this state");

			var user = entry.Room.Users.FirstOrDefault(u => u.UserID == userId);

			if (user is null)
				throw new InvalidStateException("User is not in the room");

			if (user.VotedToSkipIntro)
				return;

			user.VotedToSkipIntro = true;
			await Clients.Group($"room:{entry.Room.RoomID}").UserVotedToSkipIntro(userId, true);

			if (
				entry.Room.Users.Count(u => u.VotedToSkipIntro)
				> entry.Room.Users.Count(u => u.State == MultiplayerUserState.Playing) / 2
			)
				await Clients.Group($"room:{entry.Room.RoomID}").VoteToSkipIntroPassed();
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public async Task InvitePlayer(int targetUserId)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		if (userId == targetUserId) // if you somehow manage to do it, you deserve the exception D:<
			throw new InvalidStateException("Cannot invite yourself");

		var roomId = multiplayerRoomService.GetUserRoomId(userId);

		if (roomId is null)
			throw new InvalidStateException("User is not in a room");

		var entry = multiplayerRoomService.GetRoomById(roomId.Value);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		if (entry.Room.Users.Any(u => u.UserID == targetUserId))
			throw new InvalidStateException("Target user is already in the room");

		var isBlocked = db.Relationships.Any(r =>
			(r.UserId == userId && r.TargetId == targetUserId && r.Type == RelationshipType.Block)
			|| (
				r.UserId == targetUserId && r.TargetId == userId && r.Type == RelationshipType.Block
			)
		);

		if (isBlocked)
			throw new InvalidStateException(
				"Cannot invite a user who has blocked you or whom you have blocked"
			);

		await Clients
			.Users(targetUserId.ToString())
			.Invited(userId, entry.Room.RoomID, entry.Room.Settings.Password);
	}

	public async Task<MultiplayerRoom> CreateRoom(MultiplayerRoom room)
	{
		await LeaveRoom();
		var newRoomId = multiplayerRoomService.NextRoomId();

		var userId = int.Parse(Context.UserIdentifier!);

		var multiplayerRoom = new MultiplayerRoom(newRoomId);
		multiplayerRoom.Settings = room.Settings;

		var newRoom = new RoomEntry(multiplayerRoom, room.Settings.Password);

		foreach (var playlistItem in room.Playlist)
		{
			playlistItem.ID = newRoom.NextPlaylistItemId();
			playlistItem.OwnerID = userId;
			newRoom.Room.Playlist.Add(playlistItem);
		}

		if (newRoom.Room.Playlist.Count > 0)
			newRoom.Room.Settings.PlaylistItemId = newRoom.Room.Playlist[0].ID;

		var host = new MultiplayerRoomUser(userId);
		newRoom.Room.Users.Add(host);
		newRoom.Room.Host = host;

		var chatChannel = new ChatChannel
		{
			Name = $"#mp_{newRoom.Room.RoomID}",
			Description = room.Settings.Name,
			Type = ChatChannelType.Multiplayer,
		};
		db.ChatChannels.Add(chatChannel);

		await db.SaveChangesAsync();

		var channelId = db.ChatChannels.FirstOrDefault(c => c.Name == chatChannel.Name)?.Id;

		newRoom.Room.ChannelID = channelId ?? -1;

		db.ChatChannelUsers.Add(
			new ChatChannelUser { ChannelId = newRoom.Room.ChannelID, UserId = userId }
		);

		await db.SaveChangesAsync();

		if (room.Settings.MatchType == MatchType.TeamVersus)
		{
			multiplayerRoom.MatchState = TeamVersusRoomState.CreateDefault();
			host.MatchState = new TeamVersusUserState { TeamID = 0 };
		}

		multiplayerRoomService.TryAddRoom(newRoom);

		await Groups.AddToGroupAsync(Context.ConnectionId, $"room:{newRoom.Room.RoomID}");

		return newRoom.Room;
	}

	public async Task<MultiplayerRoom> JoinRoom(long roomId)
	{
		return await JoinRoomWithPassword(roomId, string.Empty);
	}

	public async Task<MultiplayerRoom> JoinRoomWithPassword(long roomId, string password)
	{
		var userId = int.Parse(Context.UserIdentifier!);

		var entry = multiplayerRoomService.GetRoomById(roomId);

		if (entry is null)
			throw new InvalidStateException("Room not found");

		await entry.Lock.WaitAsync();
		try
		{
			if (
				!string.IsNullOrEmpty(entry.Room.Settings.Password)
				&& entry.Room.Settings.Password != password
			)
				throw new InvalidStateException("Incorrect password");

			if (entry.Room.Users.Any(u => u.UserID == userId))
				await Groups.AddToGroupAsync(Context.ConnectionId, $"room:{entry.Room.RoomID}");
			else
			{
				var user = new MultiplayerRoomUser(userId);

				if (entry.Room.Settings.MatchType == MatchType.TeamVersus)
				{
					var team0Count = entry.Room.Users.Count(u =>
						u.MatchState is TeamVersusUserState { TeamID: 0 }
					);
					var team1Count = entry.Room.Users.Count(u =>
						u.MatchState is TeamVersusUserState { TeamID: 1 }
					);

					user.MatchState =
						team0Count <= team1Count
							? new TeamVersusUserState { TeamID = 0 }
							: new TeamVersusUserState { TeamID = 1 };
				}

				entry.Room.Users.Add(user);

				multiplayerRoomService.TrackUser(userId, entry.Room.RoomID);

				await Groups.AddToGroupAsync(Context.ConnectionId, $"room:{entry.Room.RoomID}");
				await Clients.OthersInGroup($"room:{entry.Room.RoomID}").UserJoined(user);
			}

			var chatChannel = await db.ChatChannels.FirstOrDefaultAsync(c =>
				c.Id == entry.Room.ChannelID
			);

			if (chatChannel is not null)
			{
				var chatChannelUser = await db.ChatChannelUsers.FirstOrDefaultAsync(c =>
					c.ChannelId == chatChannel.Id && c.UserId == userId
				);

				if (chatChannelUser is null)
				{
					db.ChatChannelUsers.Add(
						new ChatChannelUser { ChannelId = chatChannel.Id, UserId = userId }
					);

					await db.SaveChangesAsync();
				}
			}

			return entry.Room;
		}
		finally
		{
			entry.Lock.Release();
		}
	}

	public Task<MatchmakingPool[]> GetMatchmakingPoolsOfType(MatchmakingPoolType type)
	{
		throw new NotImplementedException();
	}

	public Task<MatchmakingJoinLobbyResponse> MatchmakingJoinLobbyWithParams(
		MatchmakingJoinLobbyRequest request
	)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingLeaveLobby()
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingJoinQueue(int poolId)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingLeaveQueue()
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingAcceptInvitation()
	{
		throw new NotImplementedException();
	}

	public Task<MatchmakingIssueDuelResponse> MatchmakingIssueDuel(
		MatchmakingIssueDuelRequest request
	)
	{
		throw new NotImplementedException();
	}

	public Task<MatchmakingAcceptDuelResponse> MatchmakingAcceptDuel(
		MatchmakingAcceptDuelRequest request
	)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingDeclineInvitation()
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingToggleSelection(long playlistItemId)
	{
		throw new NotImplementedException();
	}

	public Task MatchmakingSkipToNextStage()
	{
		throw new NotImplementedException();
	}

	public Task DiscardCards(RankedPlayCardItem[] cards)
	{
		throw new NotImplementedException();
	}

	public Task PlayCard(RankedPlayCardItem card)
	{
		throw new NotImplementedException();
	}
}
