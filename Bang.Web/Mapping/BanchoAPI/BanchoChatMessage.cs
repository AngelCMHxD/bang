using System.Text.Json.Serialization;
using Bang.Database.Entities;

namespace Bang.Web.Mapping.BanchoAPI;

public class BanchoChatMessage
{
	public long MessageId { get; set; }
	public int ChannelId { get; set; }
	public int SenderId { get; set; }
	public string Content { get; set; } = string.Empty;
	public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
	public bool IsAction { get; set; }
	public string Type { get; set; } = "plain";
	public string Uuid { get; set; } = string.Empty;

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public BanchoUser? Sender { get; set; }

	public ChatMessage ToEntity() =>
		new()
		{
			Id = MessageId,
			ChatChannelId = ChannelId,
			SenderId = SenderId,
			Content = Content,
			Timestamp = Timestamp,
			Type = IsAction ? "action" : Type,
		};

	public static BanchoChatMessage FromEntity(
		ChatMessage message,
		bool includeSender = false,
		string? uuid = null
	) =>
		new()
		{
			MessageId = message.Id,
			ChannelId = message.ChatChannelId,
			SenderId = message.SenderId,
			Content = message.Content,
			Timestamp = message.Timestamp,
			IsAction = string.Equals(message.Type, "action", StringComparison.OrdinalIgnoreCase),
			Type = message.Type,
			Uuid = uuid ?? message.Uuid ?? string.Empty,
			Sender =
				includeSender && message.Sender != null
					? BanchoUser.FromEntity(message.Sender)
					: null,
		};
}
