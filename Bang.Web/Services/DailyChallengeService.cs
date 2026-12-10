using System.Collections.Concurrent;
using Bang.Database;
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
				multiplayerRoomService.TryRemoveRoom(_current.Room.RoomID);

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
}
