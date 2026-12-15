using System.Security.Claims;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Bang.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/chat")]
public class ChatController(
	BangDbContext db,
	NotificationWebSocketService notificationWebSocketService,
	DailyChallengeService dailyChallengeService
) : ControllerBase
{
	private int GetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!;
		return int.Parse(id);
	}

	private int? TryGetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
		return int.TryParse(id, out int parsed) ? parsed : null;
	}

	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	[HttpGet("channels")]
	public async Task<IActionResult> GetChatChannels(CancellationToken ct)
	{
		var channels = (
			await db
				.ChatChannels.AsNoTracking()
				.Where(c => c.Type == ChatChannelType.Public)
				.ToArrayAsync(ct)
		)
			.Select(c => BanchoChatChannel.FromEntity(c))
			.ToArray();

		return BanchoJsonResult(channels);
	}

	[Authorize]
	[HttpPut("channels/{channelId:int}/users/{userId:int}")]
	public async Task<IActionResult> AddUserToChannel(
		int channelId,
		int userId,
		CancellationToken ct
	)
	{
		if (userId != GetCurrentUserId())
			return Forbid();

		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);
		var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

		if (channel == null || user == null)
			return NotFound();

		var membership = await db.ChatChannelUsers.FirstOrDefaultAsync(
			cu => cu.ChannelId == channelId && cu.UserId == userId,
			ct
		);

		var currentDailyChallenge = await dailyChallengeService.GetCurrentChallengeAsync(ct);

		var isDailyChallengeJoin =
			channel.Type == ChatChannelType.Multiplayer
			&& channelId == currentDailyChallenge?.Room.ChannelID;

		if (
			channel.Type is not (ChatChannelType.Public or ChatChannelType.Announce)
			&& membership is null
			&& !isDailyChallengeJoin
		)
			return Forbid();

		if (membership == null)
		{
			membership = new ChatChannelUser { ChannelId = channelId, UserId = userId };
			await db.ChatChannelUsers.AddAsync(membership, ct);
			await db.SaveChangesAsync(ct);
		}

		long? lastMessageId = await db
			.ChatMessages.AsNoTracking()
			.Where(m => m.ChatChannelId == channelId)
			.MaxAsync(m => (long?)m.Id, ct);

		var banchoChannel = BanchoChatChannel.FromEntity(
			channel,
			lastMessageId: lastMessageId,
			lastReadId: membership.LastReadId
		);

		await notificationWebSocketService.SendEventAsync(
			[userId],
			"chat.channel.join",
			banchoChannel
		);

		return BanchoJsonResult(banchoChannel);
	}

	[Authorize]
	[HttpDelete("channels/{channelId:int}/users/{userId:int}")]
	public async Task<IActionResult> RemoveUserFromChannel(
		int channelId,
		int userId,
		CancellationToken ct
	)
	{
		if (userId != GetCurrentUserId())
			return Forbid();

		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);
		var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

		if (channel == null || user == null)
			return NotFound();

		await db
			.ChatChannelUsers.Where(cu => cu.ChannelId == channelId && cu.UserId == userId)
			.ExecuteDeleteAsync(ct);

		await notificationWebSocketService.SendEventAsync(
			[userId],
			"chat.channel.part",
			BanchoChatChannel.FromEntity(channel)
		);

		return Ok();
	}

	[HttpGet("channels/{channelId:int}/messages")]
	public async Task<IActionResult> GetChatMessages(
		int channelId,
		CancellationToken ct,
		[FromQuery(Name = "since")] long? since = null,
		[FromQuery(Name = "until")] long? until = null,
		[FromQuery(Name = "limit")] int limit = 50
	)
	{
		limit = Math.Clamp(limit, 1, 50);

		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);

		if (channel == null)
			return NotFound();

		var currentUserId = TryGetCurrentUserId();
		var membership = await db
			.ChatChannelUsers.AsNoTracking()
			.FirstOrDefaultAsync(cu => cu.ChannelId == channelId && cu.UserId == currentUserId, ct);

		if (
			channel.Type is not (ChatChannelType.Public or ChatChannelType.Announce)
			&& membership is null
		)
			return Forbid();

		var query = db
			.ChatMessages.AsNoTracking()
			.Include(m => m.Sender)
			.Where(m => m.ChatChannelId == channelId);

		if (since.HasValue)
			query = query.Where(m => m.Id > since.Value);

		if (until.HasValue)
			query = query.Where(m => m.Id < until.Value);

		var rawMessages = await query.OrderByDescending(m => m.Id).Take(limit).ToArrayAsync(ct);

		var messages = rawMessages
			.OrderBy(m => m.Id)
			.Select(m => BanchoChatMessage.FromEntity(m, includeSender: true))
			.ToArray();

		return BanchoJsonResult(messages);
	}

	[Authorize]
	[HttpPost("channels/{channelId:int}/messages")]
	public async Task<IActionResult> PostChatMessage(
		int channelId,
		[FromForm(Name = "message")] string? message,
		[FromForm(Name = "is_action")] bool isAction,
		[FromForm(Name = "uuid")] string? uuid,
		CancellationToken ct
	)
	{
		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);

		if (channel == null)
			return NotFound();

		var userId = GetCurrentUserId();
		var currentUser = await db
			.Users.AsNoTracking()
			.FirstOrDefaultAsync(u => u.Id == userId, ct);

		if (currentUser == null)
			return Unauthorized();

		var membership = await db.ChatChannelUsers.AnyAsync(
			cu => cu.ChannelId == channelId && cu.UserId == userId,
			ct
		);

		if (!membership || channel.Type == ChatChannelType.Announce)
			return Forbid();

		var newMessage = new ChatMessage
		{
			ChatChannelId = channelId,
			SenderId = userId,
			Type = isAction ? "action" : "plain",
			Content = message ?? string.Empty,
			Uuid = uuid ?? string.Empty,
		};

		await db.ChatMessages.AddAsync(newMessage, ct);
		await db.SaveChangesAsync(ct);

		newMessage.Sender = currentUser;

		var banchoMessage = BanchoChatMessage.FromEntity(
			newMessage,
			includeSender: true,
			uuid: uuid
		);

		var channelMembers = await db
			.ChatChannelUsers.AsNoTracking()
			.Where(cu => cu.ChannelId == channelId)
			.Select(cu => cu.UserId)
			.ToArrayAsync(ct);

		await notificationWebSocketService.SendEventAsync(
			channelMembers,
			"chat.message.new",
			new
			{
				Messages = new[] { banchoMessage },
				Users = new[] { BanchoUser.FromEntity(currentUser) },
			}
		);

		return BanchoJsonResult(banchoMessage);
	}

	[HttpGet("channels/{channelId:int}")]
	public async Task<IActionResult> GetChatChannel(int channelId, CancellationToken ct)
	{
		var channel = await db
			.ChatChannels.AsNoTracking()
			.FirstOrDefaultAsync(c => c.Id == channelId, ct);

		if (channel == null)
			return NotFound();

		var memberships = await db
			.ChatChannelUsers.AsNoTracking()
			.Include(cu => cu.User)
			.Where(cu => cu.ChannelId == channelId)
			.ToArrayAsync(ct);

		int? currentUserId = TryGetCurrentUserId();
		if (
			channel.Type != ChatChannelType.Public
			&& memberships.All(m => m.UserId != currentUserId)
		)
			return Forbid();

		var users = memberships.Select(cu => BanchoUser.FromEntity(cu.User)).ToArray();

		long? lastMessageId = await db
			.ChatMessages.AsNoTracking()
			.Where(m => m.ChatChannelId == channelId)
			.MaxAsync(m => (long?)m.Id, ct);

		long? lastReadId = currentUserId.HasValue
			? memberships.FirstOrDefault(m => m.UserId == currentUserId.Value)?.LastReadId
			: null;

		int[]? pmUserIds = null;
		if (channel.Type == ChatChannelType.DirectMessage && currentUserId.HasValue)
		{
			var other = memberships.FirstOrDefault(m => m.UserId != currentUserId.Value)?.User;
			if (other != null)
			{
				channel.Name = other.Username;
				pmUserIds = [other.Id];
			}
		}

		return BanchoJsonResult(
			new
			{
				Channel = BanchoChatChannel.FromEntity(
					channel,
					lastMessageId: lastMessageId,
					lastReadId: lastReadId,
					users: pmUserIds
				),
				Users = users,
			}
		);
	}

	[Authorize]
	[HttpGet("updates")]
	public async Task<IActionResult> GetChatUpdates(
		[FromQuery(Name = "since")] long since,
		CancellationToken ct
	)
	{
		int userId = GetCurrentUserId();

		var memberships = await db
			.ChatChannelUsers.AsNoTracking()
			.Include(cu => cu.Channel)
			.Where(cu => cu.UserId == userId)
			.ToArrayAsync(ct);

		var joinedChannelIds = memberships.Select(cu => cu.ChannelId).ToArray();

		var lastMessageIds = await db
			.ChatMessages.AsNoTracking()
			.Where(m => joinedChannelIds.Contains(m.ChatChannelId))
			.GroupBy(m => m.ChatChannelId)
			.Select(g => new { ChannelId = g.Key, LastId = g.Max(m => m.Id) })
			.ToDictionaryAsync(x => x.ChannelId, x => (long?)x.LastId, ct);

		var pmChannelIds = memberships
			.Where(m => m.Channel.Type == ChatChannelType.DirectMessage)
			.Select(m => m.ChannelId)
			.ToArray();

		var pmOtherUsers =
			pmChannelIds.Length == 0
				? new Dictionary<int, User>()
				: await db
					.ChatChannelUsers.AsNoTracking()
					.Include(cu => cu.User)
					.Where(cu => pmChannelIds.Contains(cu.ChannelId) && cu.UserId != userId)
					.ToDictionaryAsync(cu => cu.ChannelId, cu => cu.User, ct);

		var presence = memberships
			.Select(m =>
			{
				var ch = m.Channel;
				int[]? pmUsers = null;
				if (
					ch.Type == ChatChannelType.DirectMessage
					&& pmOtherUsers.TryGetValue(ch.Id, out var other)
				)
				{
					ch.Name = other.Username;
					pmUsers = [other.Id];
				}

				return BanchoChatChannel.FromEntity(
					ch,
					lastMessageId: lastMessageIds.GetValueOrDefault(ch.Id),
					lastReadId: m.LastReadId,
					users: pmUsers
				);
			})
			.ToArray();

		var rawMessages = await db
			.ChatMessages.AsNoTracking()
			.Where(m => joinedChannelIds.Contains(m.ChatChannelId) && m.Id > since)
			.OrderBy(m => m.Id)
			.Include(m => m.Sender)
			.ToArrayAsync(ct);

		var messages = rawMessages
			.Select(m => BanchoChatMessage.FromEntity(m, includeSender: true))
			.ToArray();

		return BanchoJsonResult(new { Messages = messages, Presence = presence });
	}

	[Authorize]
	[HttpPost("new")]
	public async Task<IActionResult> CreatePM(
		[FromForm(Name = "target_id")] int targetId,
		[FromForm(Name = "message")] string? message,
		[FromForm(Name = "is_action")] bool isAction,
		[FromForm(Name = "uuid")] string? uuid,
		CancellationToken ct
	)
	{
		var targetUser = await db
			.Users.AsNoTracking()
			.FirstOrDefaultAsync(u => u.Id == targetId, ct);

		if (targetUser == null)
			return BadRequest(new { error = "invalid_request", message = "Target user not found" });

		var currentUserId = GetCurrentUserId();
		var currentUser = await db
			.Users.AsNoTracking()
			.FirstOrDefaultAsync(u => u.Id == currentUserId, ct);

		if (currentUser == null)
			return Unauthorized();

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

		var newMessage = new ChatMessage
		{
			ChatChannelId = channel.Id,
			SenderId = currentUserId,
			Type = isAction ? "action" : "plain",
			Content = message ?? string.Empty,
			Uuid = uuid ?? string.Empty,
		};

		await db.ChatMessages.AddAsync(newMessage, ct);
		await db.SaveChangesAsync(ct);

		newMessage.Sender = currentUser;

		var banchoMessage = BanchoChatMessage.FromEntity(
			newMessage,
			includeSender: true,
			uuid: uuid
		);

		await notificationWebSocketService.SendEventAsync(
			new[] { currentUserId, targetId }.Distinct(),
			"chat.message.new",
			new
			{
				Messages = new[] { banchoMessage },
				Users = new[] { BanchoUser.FromEntity(currentUser) },
			}
		);

		channel.Name = targetUser.Username;

		return BanchoJsonResult(
			new
			{
				Channel = BanchoChatChannel.FromEntity(
					channel,
					lastMessageId: newMessage.Id,
					users: [targetId]
				),
				Message = banchoMessage,
			}
		);
	}

	[Authorize]
	[HttpPut("channels/{channelId:int}/mark-as-read/{messageId:long}")]
	public async Task<IActionResult> MarkChannelAsRead(
		int channelId,
		long messageId,
		CancellationToken ct
	)
	{
		int userId = GetCurrentUserId();

		var membership = await db.ChatChannelUsers.FirstOrDefaultAsync(
			cu => cu.ChannelId == channelId && cu.UserId == userId,
			ct
		);

		if (membership == null)
			return NotFound();

		if (membership.LastReadId == null || messageId > membership.LastReadId)
		{
			membership.LastReadId = messageId;
			await db.SaveChangesAsync(ct);
		}

		return Ok();
	}

	[HttpPost("ack")]
	[HttpGet("ack")]
	public async Task<IActionResult> ChatAck(CancellationToken ct)
	{
		return Ok(new { silences = Array.Empty<object>() });
	}
}
