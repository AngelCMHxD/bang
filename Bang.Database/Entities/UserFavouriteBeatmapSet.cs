namespace Bang.Database.Entities;

public class UserFavouriteBeatmapSet
{
	public int UserId { get; set; }
	public int BeatmapSetId { get; set; }
	public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

	public User User { get; set; } = null!;
	public BeatmapSet BeatmapSet { get; set; } = null!;
}
