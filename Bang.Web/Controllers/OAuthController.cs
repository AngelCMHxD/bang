using Bang.Database;
using Bang.Database.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
public class OAuthController(BangDbContext db) : ControllerBase
{
	private async Task<IActionResult> GetRefreshTokenResult(
		string? refreshToken,
		CancellationToken ct
	)
	{
		if (string.IsNullOrEmpty(refreshToken))
			return BadRequest(new { error = "invalid_request" });

		OAuthToken? token = await db
			.OAuthTokens.Include(t => t.User)
			.FirstOrDefaultAsync(t => t.RefreshToken == refreshToken, ct);

		if (
			token == null
			|| token.RevokedAt != null
			|| token.CreatedAt.AddDays(30) < DateTime.UtcNow
		)
			return BadRequest(
				new { error = "invalid_grant", message = "Invalid or expired refresh token" }
			);

		token.RevokedAt = DateTime.UtcNow;

		OAuthToken newToken = new OAuthToken
		{
			UserId = token.UserId,
			AccessToken = Guid.NewGuid().ToString("N"),
			RefreshToken = Guid.NewGuid().ToString("N"),
			Scopes = "*",
			ExpiresAt = DateTime.UtcNow.AddDays(7),
		};

		db.OAuthTokens.Add(newToken);
		await db.SaveChangesAsync(ct);

		return Ok(
			new
			{
				token_type = "Bearer",
				expires_in = (int)(newToken.ExpiresAt - DateTime.UtcNow).TotalSeconds,
				access_token = newToken.AccessToken,
				refresh_token = newToken.RefreshToken,
			}
		);
	}

	private async Task<IActionResult> GetPasswordGrantResult(
		string? username,
		string? password,
		CancellationToken ct
	)
	{
		if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
			return BadRequest(new { error = "invalid_request" });

		User? user = await db.Users.FirstOrDefaultAsync(
			u => EF.Functions.Like(u.Username, username),
			ct
		);
		if (user == null)
			return BadRequest(
				new { error = "invalid_grant", message = "Incorrect username/password" }
			);

		PasswordHasher<User> hasher = new PasswordHasher<User>();
		if (
			user.PasswordHash != null
			&& hasher.VerifyHashedPassword(user, user.PasswordHash, password)
				== PasswordVerificationResult.Failed
		)
			return BadRequest(
				new { error = "invalid_grant", message = "Incorrect username/password" }
			);

		OAuthToken token = new OAuthToken
		{
			UserId = user.Id,
			AccessToken = Guid.NewGuid().ToString("N"),
			RefreshToken = Guid.NewGuid().ToString("N"),
			Scopes = "*",
			ExpiresAt = DateTime.UtcNow.AddDays(7),
		};

		db.OAuthTokens.Add(token);
		await db.SaveChangesAsync(ct);

		return Ok(
			new
			{
				token_type = "Bearer",
				expires_in = (int)(token.ExpiresAt - DateTime.UtcNow).TotalSeconds,
				access_token = token.AccessToken,
				refresh_token = token.RefreshToken,
			}
		);
	}

	[HttpPost("/oauth/token")]
	public async Task<IActionResult> IssueToken(
		[FromForm(Name = "grant_type")] string grantType,
		[FromForm] string? username,
		[FromForm] string? password,
		[FromForm(Name = "refresh_token")] string? refreshToken,
		CancellationToken ct
	)
	{
		return grantType switch
		{
			"password" => await GetPasswordGrantResult(username, password, ct),
			"refresh_token" => await GetRefreshTokenResult(refreshToken, ct),
			_ => BadRequest(new { error = "unsupported_grant_type" }),
		};
	}

	[Authorize]
	[HttpDelete("/api/v2/oauth/tokens/current")]
	public async Task<IActionResult> RevokeCurrentToken(CancellationToken ct)
	{
		var oauthToken = Request.Headers["Authorization"].ToString().Replace("Bearer ", "");

		var token = await db.OAuthTokens.FirstOrDefaultAsync(t => t.AccessToken == oauthToken, ct);

		if (token is not null)
		{
			token.RevokedAt = DateTime.UtcNow;
			await db.SaveChangesAsync(ct);
		}

		return NoContent();
	}
}
