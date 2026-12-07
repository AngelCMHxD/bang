namespace Bang.Database.Entities;

public enum ChatChannelType
{
	Public,
	Private,
	Multiplayer,
	Spectator,
	Temporary, // idek what it does tbh, and is deprecated in the official api. keeping it just in case :P
	DirectMessage, // official api's equivalent of "PM" type
	Group,
	Announce,
}

public class ChatChannel
{
	public int Id { get; set; }
	public string Name { get; set; } = string.Empty;
	public string? Description { get; set; }
	public string? Icon { get; set; }
	public ChatChannelType Type { get; set; }
	public int? MessageLengthLimit { get; set; } = int.MaxValue;
	public bool Moderated { get; set; }

	public DateTimeOffset CreatedAt { get; set; }
}
