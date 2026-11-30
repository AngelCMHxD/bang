using System.Security.Claims;
using System.Text.Encodings.Web;
using Bang.Database;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Bang.Web.Auth;

public class OAuthTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    BangDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public static string SchemeName = "BangBearer";
    
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
            return AuthenticateResult.NoResult();

        var header = headerValues.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var rawToken = header.Split(" ", 2)[1].Trim();

        if (string.IsNullOrEmpty(rawToken))
            return AuthenticateResult.Fail("No bearer token");

        var token = await db.OAuthTokens
            .AsNoTracking()
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.AccessToken == rawToken);

        if (token == null || token.RevokedAt != null || token.ExpiresAt < DateTime.UtcNow)
            return AuthenticateResult.Fail("Invalid or expired token");

        if (token.User.IsRestricted)
            return AuthenticateResult.Fail("Restricted user");

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, token.User.Id.ToString()),
            new Claim(ClaimTypes.Name, token.User.Username)
        };
        
        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return AuthenticateResult.Success(ticket);
    }
}