namespace Bang.Database.Entities;

public class ChatMessage
{
	public long Id { get; set; }
	public int ChatChannelId { get; set; }
	public int SenderId { get; set; }
	public required string Content { get; set; }
	public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
	public string Type { get; set; } = "plain"; // plain, markdown, action.
	public string Uuid { get; set; } = string.Empty;

	public User Sender { get; set; } = null!;
}
