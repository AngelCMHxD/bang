using System.Security.Claims;

namespace Bang.Web.Auth;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id)
            ? id
            : throw new UnauthorizedAccessException("Missing or invalid user ID claim");
    }
    
    public static string GetUsername(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.Name);
        return !string.IsNullOrEmpty(value)
            ? value
            : throw new UnauthorizedAccessException("Missing or invalid username claim");
    }
}