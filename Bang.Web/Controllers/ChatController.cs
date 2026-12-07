using System.Security.Claims;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace Bang.Web.Controllers;

public class PostChatMessageBody
{
	public string Message { get; set; } = string.Empty;

	[JsonProperty("is_action")]
	public bool IsAction { get; set; } = false;
}

public class CreatePMBody
{
	[JsonProperty("target_id")]
	public int TargetId { get; set; }
	public string? Message { get; set; }

	[JsonProperty("is_action")]
	public bool IsAction { get; set; } = false;
	public string? Uuid { get; set; }
}

[ApiController]
[Route("api/v2/chat")]
public class ChatController(BangDbContext db) : ControllerBase
{
	private int GetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!;
		return int.Parse(id);
	}

	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	[HttpGet("channels")]
	public async Task<IActionResult> GetChatChannels(CancellationToken ct)
	{
		var channels = db
			.ChatChannels.AsNoTracking()
			.Where(c => c.Type == ChatChannelType.Public)
			.Select(c => BanchoChatChannel.FromEntity(c))
			.ToArray();

		return BanchoJsonResult(channels);
	}

	[HttpPut("channels/{channelId:int}/users/{userId:int}")]
	public async Task<IActionResult> AddUserToChannel(
		int channelId,
		int userId,
		CancellationToken ct
	)
	{
		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);
		var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

		if (channel == null || user == null)
			return NotFound();

		// check if user is already in channel
		var isUserInChannel = await db.ChatChannelUsers.AnyAsync(
			cu => cu.ChannelId == channelId && cu.UserId == userId,
			ct
		);

		if (!isUserInChannel)
			await db.ChatChannelUsers.AddAsync(
				new Database.Entities.ChatChannelUser { ChannelId = channelId, UserId = userId },
				ct
			);

		await db.SaveChangesAsync(ct);

		return BanchoJsonResult(BanchoChatChannel.FromEntity(channel));
	}

	[HttpDelete("channels/{channelId:int}/users/{userId:int}")]
	public async Task<IActionResult> RemoveUserFromChannel(
		int channelId,
		int userId,
		CancellationToken ct
	)
	{
		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);
		var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

		if (channel == null || user == null)
			return NotFound();

		await db
			.ChatChannelUsers.Where(cu => cu.ChannelId == channelId && cu.UserId == userId)
			.ExecuteDeleteAsync(ct);

		return Ok();
	}

	[HttpGet("channels/{channelId:int}/messages")]
	public async Task<IActionResult> GetChatMessages(
		[FromQuery(Name = "since")] int since,
		[FromQuery(Name = "until")] int until,
		int channelId,
		CancellationToken ct,
		[FromQuery(Name = "limit")] int limit = 50
	)
	{
		limit = Math.Min(limit, 50);

		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);

		if (channel == null)
			return NotFound();

		var messages = await db
			.ChatMessages.AsNoTracking()
			.Where(m => m.ChatChannelId == channelId)
			.OrderByDescending(m => m.Timestamp)
			.Take(limit)
			.Include(m => m.Sender)
			.Select(m => BanchoChatMessage.FromEntity(m, includeSender: true))
			.ToArrayAsync(ct);

		return BanchoJsonResult(messages);
	}

	[Authorize]
	[HttpPost("channels/{channelId:int}/messages")]
	public async Task<IActionResult> PostChatMessage(
		int channelId,
		[FromBody] PostChatMessageBody message,
		CancellationToken ct
	)
	{
		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);

		if (channel == null)
			return NotFound();

		var newMessage = new ChatMessage
		{
			ChatChannelId = channelId,
			SenderId = GetCurrentUserId(),
			Type = message.IsAction ? "action" : "plain",
			Content = message.Message,
		};

		await db.ChatMessages.AddAsync(newMessage, ct);
		await db.SaveChangesAsync(ct);

		return BanchoJsonResult(BanchoChatMessage.FromEntity(newMessage, includeSender: true));
	}

	[Authorize]
	[HttpGet("updates")]
	public async Task<IActionResult> GetChatUpdates(
		[FromQuery(Name = "since")] int since,
		CancellationToken ct
	)
	{
		int userId = GetCurrentUserId();

		var joinedChannels = await db
			.ChatChannelUsers.AsNoTracking()
			.Where(cu => cu.UserId == userId)
			.Select(cu => cu.ChannelId)
			.ToArrayAsync(ct);

		var messages = await db
			.ChatMessages.AsNoTracking()
			.Where(m => joinedChannels.Contains(m.ChatChannelId) && m.Id > since)
			.OrderBy(m => m.Id)
			.Include(m => m.Sender)
			.Select(m => BanchoChatMessage.FromEntity(m, includeSender: true))
			.ToArrayAsync(ct);

		return BanchoJsonResult(new { Messages = messages, Presence = Array.Empty<object>() });
	}

	[Authorize]
	[HttpPost("new")]
	public async Task<IActionResult> CreatePM([FromBody] CreatePMBody body, CancellationToken ct)
	{
		var targetUser = await db
			.Users.AsNoTracking()
			.FirstOrDefaultAsync(u => u.Id == body.TargetId, ct);

		if (targetUser == null)
			return BadRequest(new { error = "invalid_request", message = "Target user not found" });

		var currentUserId = GetCurrentUserId();
		var targetId = targetUser.Id;
		var max = Math.Max(currentUserId, targetId);
		var min = Math.Min(currentUserId, targetId);

		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(
				c => c.Type == ChatChannelType.DirectMessage && c.Name == $"pm_{min}_{max}",
				ct
			);

		if (channel == null)
		{
			channel = new ChatChannel
			{
				Name = $"pm_{min}_{max}",
				Type = ChatChannelType.DirectMessage,
			};

			await db.ChatChannels.AddAsync(channel, ct);
			await db.SaveChangesAsync(ct);
		}

		var existingMemberIds = await db
			.ChatChannelUsers.AsNoTracking()
			.Where(cu =>
				cu.ChannelId == channel.Id && (cu.UserId == currentUserId || cu.UserId == targetId)
			)
			.Select(cu => cu.UserId)
			.ToHashSetAsync(ct);

		foreach (int memberId in new[] { currentUserId, targetId }.Distinct())
		{
			if (!existingMemberIds.Contains(memberId))
			{
				await db.ChatChannelUsers.AddAsync(
					new ChatChannelUser { ChannelId = channel.Id, UserId = memberId },
					ct
				);
			}
		}

		if (existingMemberIds.Count < (currentUserId == targetId ? 1 : 2))
			await db.SaveChangesAsync(ct);

		var newMessage = await db.ChatMessages.AddAsync(
			new ChatMessage
			{
				ChatChannelId = channel.Id,
				SenderId = currentUserId,
				Type = body.IsAction ? "action" : "plain",
				Content = body.Message ?? string.Empty,
			},
			ct
		);
		await db.SaveChangesAsync(ct);

		channel.Name = targetUser.Username;

		return BanchoJsonResult(
			new
			{
				Channel = BanchoChatChannel.FromEntity(channel, users: [targetId]),
				Message = BanchoChatMessage.FromEntity(
					newMessage.Entity,
					includeSender: true,
					uuid: body.Uuid
				),
			}
		);
	}

	[HttpPost("ack")]
	[HttpGet("ack")]
	public async Task<IActionResult> ChatAck(CancellationToken ct)
	{
		return Ok(new { silences = Array.Empty<object>() });
	}
}
