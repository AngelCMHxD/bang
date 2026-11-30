using System.Net.WebSockets;
using System.Security.Claims;
using Bang.Database;
using Bang.Web.Auth;
using Bang.Web.Mapping;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2")]
public class UsersController(BangDbContext db) : ControllerBase
{
    [Authorize]
    [HttpGet("me/{ruleset?}")]
    public async Task<IActionResult> GetMe(string? ruleset, CancellationToken ct)
    {
        int userId = User.GetUserId();

        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.Statistics)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user is null)
            return NotFound();

        return Ok(user.ToApiUser(ruleset));
    }

    [HttpGet("users/{id:int}/{ruleset?}")]
    public async Task<IActionResult> GetUser(int id, string? ruleset, CancellationToken ct)
    {
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.Statistics)
            .FirstOrDefaultAsync(u => u.Id == id, ct);

        if (user is null)
            return NotFound();

        return Ok(user.ToApiUser(ruleset));
    }

    [HttpGet("friends")]
    public async Task<IActionResult> GetFriends(CancellationToken ct)
    {
        return Ok(Array.Empty<object>());
    }

    [HttpGet("blocks")]
    public async Task<IActionResult> GetBlocks(CancellationToken ct)
    {
        return Ok(Array.Empty<object>());
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> GetNotifications(CancellationToken ct)
    {
        return Ok(new {
            has_more = false,
            notifications = Array.Empty<object>(),
            unread_count = 0,
            notification_endpoint = $"ws://{HttpContext.Request.Host}/api/v2/notifications/websocket"
        });
    }

    [HttpGet("seasonal-backgrounds")]
    public async Task<IActionResult> GetSeasonalBackgrounds(CancellationToken ct)
    {
        return Ok(new
        {
            ends_at = DateTimeOffset.Now.AddDays(7),
            backgrounds = Array.Empty<object>()
        });
    }
    
    [HttpGet("notifications/websocket")]
    public async Task<IActionResult> GetNotificationWebsocket(CancellationToken ct)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest)
        {
            return BadRequest();
        }
    
        using var webSocket = await HttpContext.WebSockets.AcceptWebSocketAsync(); 
        var buffer = new byte[1024];

        while (webSocket.State == WebSocketState.Open)
        {
            var result = await webSocket.ReceiveAsync(buffer, HttpContext.RequestAborted);
            if (result.MessageType == WebSocketMessageType.Close)
                await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", HttpContext.RequestAborted);
        }

        return Empty;
    }
}