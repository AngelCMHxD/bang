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
public class ChatController(BangDbContext db) : ControllerBase
{
    [HttpGet("chat/updates")]
    public async Task<IActionResult> GetChatUpdates(CancellationToken ct)
    {
        return Ok(new
        {
            presence = Array.Empty<object>(),
            silences = Array.Empty<object>()
        });
    }
    
    [HttpPost("chat/ack")]
    [HttpGet("chat/ack")]
    public async Task<IActionResult> ChatAck(CancellationToken ct)
    {
        return Ok(new
        {
            silences = Array.Empty<object>(),
        });
    }
    
    [HttpGet("chat/channels")]
    public async Task<IActionResult> GetChatChannels(CancellationToken ct)
    {
        return Ok(Array.Empty<object>());
    }
}