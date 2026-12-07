namespace Bang.Database.Entities;

public class ChatChannelUser
{
	public int ChannelId { get; set; }
	public int UserId { get; set; }
	public long? LastReadId { get; set; }

	public ChatChannel Channel { get; set; } = null!;
	public User User { get; set; } = null!;
}
