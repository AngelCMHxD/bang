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
public class BeatmapsetsController(BangDbContext db, IHttpClientFactory factory) : ControllerBase
{
    [HttpGet("beatmapsets/search")]
    public async Task<IActionResult> SearchBeatmapsets(CancellationToken ct)
    {

        HttpClient client = factory.CreateClient("osu");
        HttpResponseMessage response = await client.GetAsync($"beatmapsets/search{Request.QueryString}", ct);
        string body = await response.Content.ReadAsStringAsync(ct);
        
        return new ContentResult
        {
            Content = body,
            ContentType = "application/json",
            StatusCode = (int)response.StatusCode
        };
        
    }

    [HttpGet("beatmapsets/{id:int}/download")]
    public async Task<IActionResult> DownloadBeatmapset(int id, int noVideo = 0)
    {
        return Redirect($"https://catboy.best/d/{id}{(noVideo == 1 ? "n" : "")}");
    }
}