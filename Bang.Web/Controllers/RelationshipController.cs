using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Auth;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Authorize]
[Route("/api/v2")]
public class RelationshipController(BangDbContext db) : ControllerBase
{
	private ContentResult BanchoJsonResult<T>(T value) =>
		Content(JsonSerializer.Serialize(value, BanchoJson.Options), "application/json");

	[HttpGet("friends")]
	public async Task<IActionResult> GetFriends()
	{
		int userId = User.GetUserId();

		var friends = await db
			.Relationships.AsNoTracking()
			.Include(r => r.Target)
			.Where(r => r.UserId == userId && r.Type == RelationshipType.Friend)
			.ToListAsync();

		var targetIds = friends.Select(f => f.TargetId).ToList();

		var mutualIds = await db
			.Relationships.AsNoTracking()
			.Where(r =>
				targetIds.Contains(r.UserId)
				&& r.TargetId == userId
				&& r.Type == RelationshipType.Friend
			)
			.Select(r => r.UserId)
			.ToHashSetAsync();

		var res = friends
			.Select(f =>
				BanchoRelationship.FromEntity(
					f,
					includeTarget: true,
					mutual: mutualIds.Contains(f.TargetId)
				)
			)
			.ToList();

		return BanchoJsonResult(res);
	}

	[HttpPost("friends")]
	public async Task<IActionResult> AddFriend([FromQuery(Name = "target")] int targetId)
	{
		return await AddRelationship(targetId, RelationshipType.Friend);
	}

	[HttpDelete("friends/{target}")]
	public async Task<IActionResult> RemoveFriend(int target)
	{
		return await RemoveRelationship(target, RelationshipType.Friend);
	}

	[HttpGet("blocks")]
	public async Task<IActionResult> GetBlocks()
	{
		int userId = User.GetUserId();

		var blocks = await db
			.Relationships.AsNoTracking()
			.Include(r => r.Target)
			.Where(r => r.UserId == userId && r.Type == RelationshipType.Block)
			.ToListAsync();

		var res = blocks
			.Select(f => BanchoRelationship.FromEntity(f, includeTarget: true, mutual: false))
			.ToList();

		return BanchoJsonResult(res);
	}

	[HttpPost("blocks")]
	public async Task<IActionResult> AddBlock([FromQuery(Name = "target")] int targetId)
	{
		return await AddRelationship(targetId, RelationshipType.Block);
	}

	[HttpDelete("blocks/{target}")]
	public async Task<IActionResult> RemoveBlock(int target)
	{
		return await RemoveRelationship(target, RelationshipType.Block);
	}

	private async Task<IActionResult> AddRelationship(int targetId, RelationshipType type)
	{
		int userId = User.GetUserId();

		if (userId == targetId)
			return BadRequest(
				new { error = "invalid_request", message = $"Cannot {type} yourself" }
			);

		var existingRelationship = await db.Relationships.FirstOrDefaultAsync(r =>
			r.UserId == userId && r.TargetId == targetId
		);

		var targetUser = await db.Users.FindAsync(targetId);
		if (targetUser == null)
			return BadRequest(
				new { error = "invalid_request", message = "Target user does not exist" }
			);

		bool mutuals = false;
		if (type == RelationshipType.Friend)
		{
			mutuals =
				await db.Relationships.FirstOrDefaultAsync(r =>
					r.UserId == targetId
					&& r.TargetId == userId
					&& r.Type == RelationshipType.Friend
				) != null;
		}

		if (existingRelationship != null)
		{
			if (existingRelationship.Type == type)
				return BadRequest(new { error = "invalid_request", message = $"Already {type}ed" });

			existingRelationship.Type = type;
			await db.SaveChangesAsync();
			existingRelationship.Target = targetUser;
			return BanchoJsonResult(
				new
				{
					UserRelation = BanchoRelationship.FromEntity(
						existingRelationship,
						includeTarget: true,
						mutual: mutuals
					),
				}
			);
		}

		var newRelationship = new Relationship
		{
			UserId = userId,
			TargetId = targetId,
			Type = type,
			CreatedAt = DateTime.UtcNow,
		};

		db.Relationships.Add(newRelationship);
		await db.SaveChangesAsync();

		newRelationship.Target = targetUser;

		return BanchoJsonResult(
			new
			{
				UserRelation = BanchoRelationship.FromEntity(
					newRelationship,
					includeTarget: true,
					mutual: mutuals
				),
			}
		);
	}

	private async Task<IActionResult> RemoveRelationship(int target, RelationshipType type)
	{
		int userId = User.GetUserId();

		var relationship = await db.Relationships.FirstOrDefaultAsync(r =>
			r.UserId == userId && r.TargetId == target && r.Type == type
		);

		if (relationship == null)
			return BadRequest(
				new { error = "invalid_request", message = "Relationship doesn't exist" }
			);

		db.Relationships.Remove(relationship);
		await db.SaveChangesAsync();

		return Ok();
	}
}
