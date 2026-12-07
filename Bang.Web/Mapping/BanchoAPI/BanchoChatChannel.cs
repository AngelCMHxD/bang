using System.Text.Json.Serialization;
using Bang.Database.Entities;

namespace Bang.Web.Mapping.BanchoAPI;

public class BanchoChatChannel
{
	public int ChannelId { get; set; }
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public string? Icon { get; set; }
	public string Type { get; set; } = "PUBLIC";
	public int? MessageLengthLimit { get; set; }
	public bool Moderated { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public long? LastMessageId { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public long? LastReadId { get; set; }

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public int[]? Users { get; set; }

	public ChatChannel ToEntity() =>
		new()
		{
			Id = ChannelId,
			Name = Name,
			Description = Description,
			Icon = Icon,
			Type = ParseChannelType(Type),
			MessageLengthLimit = MessageLengthLimit,
			Moderated = Moderated,
		};

	public static BanchoChatChannel FromEntity(
		ChatChannel channel,
		long? lastMessageId = null,
		long? lastReadId = null,
		int[]? users = null
	) =>
		new()
		{
			ChannelId = channel.Id,
			Name = channel.Name,
			Description = channel.Description,
			Icon = channel.Icon,
			Type = FormatChannelType(channel.Type),
			MessageLengthLimit = channel.MessageLengthLimit,
			Moderated = channel.Moderated,
			LastMessageId = lastMessageId,
			LastReadId = lastReadId,
			Users = users,
		};

	private static string FormatChannelType(ChatChannelType type) =>
		type switch
		{
			ChatChannelType.Public => "PUBLIC",
			ChatChannelType.Private => "PRIVATE",
			ChatChannelType.Multiplayer => "MULTIPLAYER",
			ChatChannelType.Spectator => "SPECTATOR",
			ChatChannelType.Temporary => "TEMPORARY",
			ChatChannelType.DirectMessage => "PM",
			ChatChannelType.Group => "GROUP",
			ChatChannelType.Announce => "ANNOUNCE",
			_ => "PUBLIC",
		};

	private static ChatChannelType ParseChannelType(string type) =>
		type.ToUpperInvariant() switch
		{
			"PUBLIC" => ChatChannelType.Public,
			"PRIVATE" => ChatChannelType.Private,
			"MULTIPLAYER" => ChatChannelType.Multiplayer,
			"SPECTATOR" => ChatChannelType.Spectator,
			"TEMPORARY" => ChatChannelType.Temporary,
			"PM" => ChatChannelType.DirectMessage,
			"GROUP" => ChatChannelType.Group,
			"ANNOUNCE" => ChatChannelType.Announce,
			_ => ChatChannelType.Public,
		};
}
