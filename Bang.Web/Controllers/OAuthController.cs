using Bang.Database;
using Bang.Database.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("oauth")]
public class OAuthController(BangDbContext db) : ControllerBase
{
    [HttpPost("token")]
    public async Task<IActionResult> IssueToken(
        [FromForm(Name = "grant_type")] string grantType,
        [FromForm] string? username,
        [FromForm] string? password,
        CancellationToken ct)
    {
        if (grantType != "password")
            return BadRequest(new { error = "unsupported_grant_type" });

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            return BadRequest(new { error = "invalid_request" });

        User? user = await db.Users.FirstOrDefaultAsync(u => EF.Functions.Like(u.Username, username), ct);
        if (user == null)
            return BadRequest(new { error = "invalid_grant", message = "Incorrect username/password" });

        PasswordHasher<User> hasher = new PasswordHasher<User>();
        if (user.PasswordHash != null && hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            return BadRequest(new { error = "invalid_grant", message = "Incorrect username/password" });

        OAuthToken token = new OAuthToken
        {
            UserId = user.Id,
            AccessToken = Guid.NewGuid().ToString("N"),
            RefreshToken = Guid.NewGuid().ToString("N"),
            Scopes = "*",
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };

        db.OAuthTokens.Add(token);
        await db.SaveChangesAsync(ct);

    return Ok(new
        {
            token_type = "Bearer",
            expires_in = (int)(token.ExpiresAt - DateTime.UtcNow).TotalSeconds,
            access_token = token.AccessToken,
            refresh_token = token.RefreshToken
        });
    }
}