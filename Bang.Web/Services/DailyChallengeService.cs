using System.Collections.Concurrent;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Rooms;
using osu.Game.Online.Spectator;
using osu.Game.Screens.OnlinePlay.DailyChallenge;
using MatchType = osu.Game.Online.Rooms.MatchType;

namespace Bang.Web.Services;

public class DailyChallengeService(
	IHttpClientFactory factory,
	MultiplayerRoomService multiplayerRoomService,
	IServiceScopeFactory scopeFactory
)
{
	private RoomEntry? _current;
	private readonly SemaphoreSlim _lock = new(1, 1);

	public async Task<RoomEntry?> GetCurrentChallengeAsync(CancellationToken ct)
	{
		if (_current is not null && _current.EndsAt > DateTimeOffset.UtcNow)
			return _current;

		await _lock.WaitAsync(ct);
		try
		{
			var osu = factory.CreateClient("osu");
			var response = await osu.GetAsync("rooms?category=daily_challenge", ct);

			if (!response.IsSuccessStatusCode)
				return null;

			var json = await response.Content.ReadAsStringAsync(ct);
			var rooms = JsonConvert.DeserializeObject<Room[]>(json);

			var room = rooms?.FirstOrDefault();

			if (room is null || room.EndDate <= DateTimeOffset.Now)
				return null;

			var detailResponse = await osu.GetAsync($"rooms/{room.RoomID}", ct);
			if (!detailResponse.IsSuccessStatusCode)
				return null;

			room = JsonConvert.DeserializeObject<Room>(
				await detailResponse.Content.ReadAsStringAsync(ct)
			);

			if (room is null || room.EndDate <= DateTimeOffset.Now)
				return null;

			var roomPlaylistItem = room.Playlist.FirstOrDefault();

			if (roomPlaylistItem is null)
				return null;

			await EnsureBeatmapInDbAsync(osu, roomPlaylistItem.Beatmap.OnlineID, ct);

			var multiplayerRoom = new MultiplayerRoom(multiplayerRoomService.NextRoomId());

			var entry = new RoomEntry(multiplayerRoom, string.Empty);

			var playlistItem = new MultiplayerPlaylistItem()
			{
				ID = entry.NextPlaylistItemId(),
				BeatmapID = roomPlaylistItem.Beatmap.OnlineID,
				RulesetID = roomPlaylistItem.RulesetID,
				RequiredMods = roomPlaylistItem.RequiredMods,
				AllowedMods = roomPlaylistItem.AllowedMods,
			};

			entry.CreateAt = room.StartDate ?? DateTimeOffset.UtcNow;
			entry.EndsAt = room.EndDate ?? DateTimeOffset.UtcNow.AddHours(1);
			entry.Category = "daily_challenge";
			entry.Room.Settings.Name = room.Name;
			entry.Room.Settings.MatchType = MatchType.Playlists;
			entry.Room.Settings.PlaylistItemId = playlistItem.ID;
			entry.Room.Playlist.Add(playlistItem);

			if (_current is not null)
			{
				await AwardPlacementsAsync(_current, ct);
				multiplayerRoomService.TryRemoveRoom(_current.Room.RoomID);
				await DeleteChatChannelAsync(_current.Room.ChannelID, ct);
			}

			var chatChannelId = await GetChatChannelCreatedAsync(entry, ct);
			entry.Room.ChannelID = chatChannelId;

			multiplayerRoomService.TryAddRoom(entry);
			_current = entry;

			return _current;
		}
		finally
		{
			_lock.Release();
		}
	}

	private async Task EnsureBeatmapInDbAsync(
		HttpClient osuClient,
		int beatmapId,
		CancellationToken ct
	)
	{
		using var scope = scopeFactory.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<BangDbContext>();

		if (await db.Beatmaps.AnyAsync(b => b.Id == beatmapId, ct))
			return;

		var map = await osuClient.GetFromJsonAsync<BanchoBeatmap>(
			$"beatmaps/lookup?id={beatmapId}",
			BanchoJson.Options,
			ct
		);
		if (map is null)
			return;

		if (await db.BeatmapSets.AnyAsync(s => s.Id == map.BeatmapsetId, ct))
			return;

		var set = await osuClient.GetFromJsonAsync<BanchoBeatmapSet>(
			$"beatmapsets/{map.BeatmapsetId}",
			BanchoJson.Options,
			ct
		);
		if (set is null)
			return;

		db.BeatmapSets.Add(set.ToEntity());
		await db.SaveChangesAsync(ct);
	}

	private async Task<int> GetChatChannelCreatedAsync(RoomEntry entry, CancellationToken ct)
	{
		using var scope = scopeFactory.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<BangDbContext>();

		if (await db.ChatChannels.AnyAsync(c => c.Id == entry.Room.ChannelID, ct))
			return entry.Room.ChannelID;

		var channelWithName = await db.ChatChannels.FirstOrDefaultAsync(
			c => c.Name == $"#mp_{entry.Room.RoomID}",
			ct
		);
		if (channelWithName is not null)
			return channelWithName.Id;

		var channel = new ChatChannel
		{
			Type = ChatChannelType.Multiplayer,
			Name = $"#mp_{entry.Room.RoomID}",
			Description = entry.Room.Settings.Name,
			CreatedAt = DateTimeOffset.UtcNow,
		};

		db.ChatChannels.Add(channel);

		await db.SaveChangesAsync(ct);

		return channel?.Id ?? 0;
	}

	private async Task DeleteChatChannelAsync(int channelId, CancellationToken ct)
	{
		if (channelId == 0)
			return;

		using var scope = scopeFactory.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<BangDbContext>();

		var channel = await db.ChatChannels.FirstOrDefaultAsync(c => c.Id == channelId, ct);
		if (channel is null)
			return;

		db.ChatChannels.Remove(channel);
		await db.SaveChangesAsync(ct);
	}

	private async Task AwardPlacementsAsync(RoomEntry entry, CancellationToken ct)
	{
		var scoreIds = entry.GetPlaylistScoreIds(entry.Room.Settings.PlaylistItemId);

		if (scoreIds.Length == 0)
			return;

		using var scope = scopeFactory.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<BangDbContext>();

		var scores = await db
			.Scores.AsNoTracking()
			.Where(s => scoreIds.Contains(s.Id) && s.Passed)
			.GroupBy(s => s.UserId)
			.Select(g => new { UserId = g.Key, BestScore = g.Max(s => s.TotalScore) })
			.OrderByDescending(s => s.BestScore)
			.ToListAsync(ct);

		if (scores.Count == 0)
			return;

		var top10Count = Math.Max(1, (int)Math.Ceiling(scores.Count * 0.1));
		var top50Count = Math.Max(1, (int)Math.Ceiling(scores.Count * 0.5));

		var top50Users = scores.Take(top50Count).Select(s => s.UserId).ToHashSet();
		var top10Users = scores.Take(top10Count).Select(s => s.UserId).ToHashSet();

		var users = await db.Users.Where(u => top50Users.Contains(u.Id)).ToListAsync(ct);

		foreach (var user in users)
		{
			user.DailyChallengeTop50PercentCount++;
			if (top10Users.Contains(user.Id))
				user.DailyChallengeTop10PercentCount++;
		}

		await db.SaveChangesAsync(ct);
	}
}
