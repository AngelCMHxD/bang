using Bang.Database;
using Microsoft.AspNetCore.Mvc;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/chat")]
public class ChatController(BangDbContext db) : ControllerBase
{
	[HttpGet("updates")]
	public async Task<IActionResult> GetChatUpdates(CancellationToken ct)
	{
		return Ok(new { presence = Array.Empty<object>(), silences = Array.Empty<object>() });
	}

	[HttpPost("ack")]
	[HttpGet("ack")]
	public async Task<IActionResult> ChatAck(CancellationToken ct)
	{
		return Ok(new { silences = Array.Empty<object>() });
	}

	[HttpGet("channels")]
	public async Task<IActionResult> GetChatChannels(CancellationToken ct)
	{
		return Ok(Array.Empty<object>());
	}
}
