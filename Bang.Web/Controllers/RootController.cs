using System.Net.WebSockets;
using System.Security.Claims;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Auth;
using Bang.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("")]
public class RootController(BangDbContext db) : ControllerBase
{
	[HttpPost("users")]
	public async Task<IActionResult> CreateUser(
		[FromForm(Name = "user[username]")] string username,
		[FromForm(Name = "user[user_email]")] string email,
		[FromForm(Name = "user[password]")] string password,
		CancellationToken ct
	)
	{
		if (
			string.IsNullOrEmpty(username)
			|| string.IsNullOrEmpty(email)
			|| string.IsNullOrEmpty(password)
		)
			return BadRequest(new { error = "invalid_request" });

		if (await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct))
			return BadRequest(
				new { error = "invalid_request", message = "Username already exists" }
			);

		if (await db.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower(), ct))
			return BadRequest(new { error = "invalid_request", message = "Email already exists" });

		var user = new Database.Entities.User
		{
			Username = username,
			Email = email,
			PasswordHash = new PasswordHasher<Database.Entities.User>().HashPassword(
				null!,
				password
			),
			CreatedAt = DateTime.UtcNow,
		};

		db.Users.Add(user);
		await db.SaveChangesAsync(ct);

		for (int rulesetId = 0; rulesetId < 4; rulesetId++)
		{
			db.UserStatistics.Add(new UserStatistic { UserId = user.Id, RulesetId = rulesetId });
		}

		await db.SaveChangesAsync(ct);

		return Ok(new { id = user.Id });
	}
}
