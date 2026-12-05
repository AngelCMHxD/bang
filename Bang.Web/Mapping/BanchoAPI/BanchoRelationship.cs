using Bang.Database.Entities;

namespace Bang.Web.Mapping.BanchoAPI;

public class BanchoRelationship
{
	public int TargetId { get; set; }
	public string RelationType { get; set; } = "friend";
	public bool Mutual { get; set; }
	public BanchoUser? Target { get; set; }

	public Relationship ToEntity(int userId) =>
		new()
		{
			UserId = userId,
			TargetId = TargetId,
			Type = string.Equals(RelationType, "block", StringComparison.OrdinalIgnoreCase)
				? RelationshipType.Block
				: RelationshipType.Friend,
		};

	public static BanchoRelationship FromEntity(
		Relationship relationship,
		bool mutual = false,
		bool includeTarget = false
	) =>
		new()
		{
			TargetId = relationship.TargetId,
			RelationType = relationship.Type == RelationshipType.Friend ? "friend" : "block",
			Mutual = mutual,
			Target = includeTarget ? BanchoUser.FromEntity(relationship.Target) : null,
		};
}
