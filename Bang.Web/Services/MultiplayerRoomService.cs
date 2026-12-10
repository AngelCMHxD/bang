using System.Collections.Concurrent;
using osu.Game.Online.Multiplayer;

namespace Bang.Web.Services;

public class RoomEntry(MultiplayerRoom room, string password)
{
	private static long _nextPlaylistItemId = 0;
	private static int _nextCountdownId = 0;

	public MultiplayerRoom Room { get; set; } = room;
	public ConcurrentDictionary<long, List<long>> PlaylistScores { get; set; } = new();
	public string Password { get; set; } = password;
	public string Category { get; set; } = "normal";
	public DateTimeOffset CreateAt { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset? EndsAt { get; set; }
	public CancellationTokenSource? CountdownCancellationTokenSource { get; set; }
	public SemaphoreSlim Lock { get; } = new(1, 1);

	public long NextPlaylistItemId() => Interlocked.Increment(ref _nextPlaylistItemId);

	public int NextCountdownId() => Interlocked.Increment(ref _nextCountdownId);

	public void AddPlaylistScore(long playlistItemId, long scoreId)
	{
		var list = PlaylistScores.GetOrAdd(playlistItemId, _ => []);
		lock (list)
		{
			list.Add(scoreId);
		}
	}

	public long[] GetPlaylistScoreIds(long playlistItemId)
	{
		if (!PlaylistScores.TryGetValue(playlistItemId, out var list))
			return [];

		lock (list)
		{
			return list.ToArray();
		}
	}
}

public class MultiplayerRoomService()
{
	private long _nextRoomId = 0;
	private readonly ConcurrentDictionary<long, RoomEntry> _rooms = new();
	private readonly ConcurrentDictionary<int, long> _userRooms = new();

	public long NextRoomId() => Interlocked.Increment(ref _nextRoomId);

	public IReadOnlyCollection<RoomEntry> GetAllRooms()
	{
		return _rooms.Values.ToArray();
	}

	public RoomEntry? GetRoomById(long roomId)
	{
		_rooms.TryGetValue(roomId, out var room);
		return room;
	}

	public long? GetUserRoomId(int userId)
	{
		_userRooms.TryGetValue(userId, out var roomId);
		if (roomId == 0)
			return null;

		return roomId;
	}

	public bool TryAddRoom(RoomEntry room)
	{
		if (!_rooms.TryAdd(room.Room.RoomID, room))
			return false;

		foreach (var user in room.Room.Users)
			_userRooms[user.UserID] = room.Room.RoomID;

		return true;
	}

	public bool TryRemoveRoom(long roomId)
	{
		if (!_rooms.TryRemove(roomId, out var room))
			return false;

		foreach (var user in room.Room.Users)
			_userRooms.TryRemove(user.UserID, out _);

		return true;
	}

	public void TrackUser(int userId, long roomId)
	{
		_userRooms[userId] = roomId;
	}

	public void UntrackUser(int userId)
	{
		_userRooms.TryRemove(userId, out _);
	}
}
