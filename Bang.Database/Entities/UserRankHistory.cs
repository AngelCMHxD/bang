namespace Bang.Database.Entities;

public class UserRankHistory
{
	public int UserId { get; set; }
	public int RulesetId { get; set; }
	public DateOnly Date { get; set; }
	public int Rank { get; set; }

	public User User { get; set; } = null!;
}
