namespace Bang.Database.Entities;

public enum RelationshipType
{
	Friend = 0,
	Block = 1,
}

public class Relationship
{
	public int UserId { get; set; }
	public int TargetId { get; set; }
	public RelationshipType Type { get; set; }
	public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

	public User User { get; set; } = null!;
	public User Target { get; set; } = null!;
}
