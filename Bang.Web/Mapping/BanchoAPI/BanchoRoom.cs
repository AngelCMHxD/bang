using System.Text.Json.Serialization;
using Bang.Database.Entities;
using Bang.Web.Services;
using osu.Game.Online.API;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Rooms;

namespace Bang.Web.Mapping.BanchoAPI;

public class BanchoRoom
{
	public long Id { get; set; }
	public string Name { get; set; } = string.Empty;
	public string Category { get; set; } = "normal";
	public string Type { get; set; } = "head_to_head";
	public string QueueMode { get; set; } = "host_only";
	public bool HasPassword { get; set; }
	public int ParticipantCount { get; set; }
	public int? MaxParticipants { get; set; }
	public int ChannelId { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public BanchoUser? Host { get; set; }

	public BanchoUser[] RecentParticipants { get; set; } = [];
	public BanchoPlaylistItem[] Playlist { get; set; } = [];

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public BanchoPlaylistItem? CurrentPlaylistItem { get; set; }

	public DateTimeOffset StartsAt { get; set; }
	public DateTimeOffset? EndsAt { get; set; }

	public static BanchoRoom FromEntry(
		RoomEntry entry,
		IReadOnlyDictionary<int, User> users,
		IReadOnlyDictionary<int, Beatmap> beatmaps
	)
	{
		var room = entry.Room;

		var playlist = room
			.Playlist.Select(item => BanchoPlaylistItem.FromEntity(item, beatmaps))
			.ToArray();

		var currentItem = playlist.FirstOrDefault(p => p.Id == room.Settings.PlaylistItemId)
			?? playlist.FirstOrDefault();

		var host =
			room.Host is not null && users.TryGetValue(room.Host.UserID, out var hostEntity)
				? BanchoUser.FromEntity(hostEntity)
				: null;

		var participants = room
			.Users.Select(u => users.TryGetValue(u.UserID, out var entity) ? entity : null)
			.Where(u => u is not null)
			.Select(u => BanchoUser.FromEntity(u!))
			.ToArray();

		return new BanchoRoom
		{
			Id = room.RoomID,
			Name = room.Settings.Name,
			Category = entry.Category,
			Type = room.Settings.MatchType switch
			{
				osu.Game.Online.Rooms.MatchType.TeamVersus => "team_versus",
				osu.Game.Online.Rooms.MatchType.Playlists => "playlists",
				_ => "head_to_head",
			},
			QueueMode = room.Settings.QueueMode switch
			{
				osu.Game.Online.Multiplayer.QueueMode.AllPlayers => "all_players",
				osu.Game.Online.Multiplayer.QueueMode.AllPlayersRoundRobin =>
					"all_players_round_robin",
				_ => "host_only",
			},
			HasPassword = !string.IsNullOrEmpty(room.Settings.Password),
			ParticipantCount = room.Users.Count,
			MaxParticipants = null,
			ChannelId = room.ChannelID,
			Host = host,
			RecentParticipants = participants,
			Playlist = playlist,
			CurrentPlaylistItem = currentItem,
			StartsAt = entry.CreateAt,
			EndsAt = entry.EndsAt,
		};
	}
}

public class BanchoPlaylistItem
{
	public long Id { get; set; }
	public int BeatmapId { get; set; }
	public int RulesetId { get; set; }
	public int OwnerId { get; set; }
	public bool Expired { get; set; }
	public APIMod[] RequiredMods { get; set; } = [];
	public APIMod[] AllowedMods { get; set; } = [];

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public BanchoBeatmap? Beatmap { get; set; }

	public static BanchoPlaylistItem FromEntity(
		MultiplayerPlaylistItem item,
		IReadOnlyDictionary<int, Beatmap> beatmaps
	) =>
		new()
		{
			Id = item.ID,
			BeatmapId = item.BeatmapID,
			RulesetId = item.RulesetID,
			OwnerId = item.OwnerID,
			Expired = item.Expired,
			RequiredMods = item.RequiredMods.ToArray(),
			AllowedMods = item.AllowedMods.ToArray(),
			Beatmap = beatmaps.TryGetValue(item.BeatmapID, out var map)
				? BanchoBeatmap.FromEntity(map, includeSet: true)
				: null,
		};
}
