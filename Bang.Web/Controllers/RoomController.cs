using System.Text.Json;
using Bang.Database;
using Bang.Web.Mapping.BanchoAPI;
using Bang.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/rooms")]
public class RoomController(MultiplayerRoomService multiplayerRoomService, BangDbContext db)
	: ControllerBase
{
	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	[HttpGet]
	public async Task<IActionResult> GetRooms(CancellationToken ct)
	{
		var rooms = multiplayerRoomService.GetAllRooms();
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
}
