using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2")]
public class BeatmapsController(BangDbContext db, IHttpClientFactory factory, IMemoryCache cache) : ControllerBase
{
    [HttpGet("beatmaps/lookup")]
    public async Task<IActionResult> GetBeatmapset(CancellationToken ct, int? id, string? checksum, string? filename)
    {
        if (id.HasValue && !string.IsNullOrWhiteSpace(checksum) && string.IsNullOrWhiteSpace(filename))
            return BadRequest(new { error = "invalid_request", message = "Must provide either id, checksum, or filename" });
        
        Beatmap? beatmap = null;
        if (!string.IsNullOrWhiteSpace(checksum))
        {
            beatmap = await db.Beatmaps
                .Include(b => b.Beatmapset)
                .FirstOrDefaultAsync(b => b.Checksum == checksum, ct);
        }

        if (beatmap is null && id.HasValue)
        {
            beatmap = await db.Beatmaps
                .Include(b => b.Beatmapset)
                .FirstOrDefaultAsync(b => b.Id == id.Value, ct);
        }

        if (beatmap == null)
        {
            if (cache.TryGetValue("beatmap_id_" + id, out string val) || cache.TryGetValue("beatmap_checksum_" + checksum, out val) || cache.TryGetValue("beatmap_filename_" + filename, out val))
            {
                if (val == "not_found")
                    return NotFound();
            }

            BanchoBeatmap? response;
            try {
                HttpClient client = factory.CreateClient("osu");
                string arguments = "";
                
                if (!string.IsNullOrWhiteSpace(checksum)) {
                    arguments = $"checksum={checksum}";
                } else if (id.HasValue) {
                    arguments = $"id={id}";
                } else if (string.IsNullOrWhiteSpace(filename)) {
                    arguments = $"filename={Uri.EscapeDataString(filename)}";
                }
                
                response = await client.GetFromJsonAsync<BanchoBeatmap>($"beatmaps/lookup?{arguments}", BanchoJson.Options, cancellationToken: ct);

                BanchoBeatmapSet? set = await client.GetFromJsonAsync<BanchoBeatmapSet>($"beatmapsets/{response.BeatmapsetId}", BanchoJson.Options, cancellationToken: ct);
                
                if (set != null)
                {
                    var existingSet = await db.BeatmapSets.Include(s => s.Beatmaps).FirstOrDefaultAsync(s => s.Id == set.Id, ct);
                    if (existingSet == null)
                    {
                        var setEntity = set.ToEntity();
                        db.BeatmapSets.Add(setEntity);
                        try
                        {
                            await db.SaveChangesAsync(ct);
                            beatmap = await db.Beatmaps
                                .Include(b => b.Beatmapset)
                                .FirstAsync(b => b.Id == response.Id, ct);
                        }
                        catch (DbUpdateException)
                        {
                            db.ChangeTracker.Clear();
                            beatmap = await db.Beatmaps
                                .Include(b => b.Beatmapset)
                                .FirstAsync(b => b.Id == response.Id, ct);
                        }
                    }
                    else
                    {
                        beatmap = existingSet.Beatmaps.FirstOrDefault(b => b.Id == response.Id);
                    }
                }
            } catch (HttpRequestException ex) {
                if (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    
                    if (id.HasValue)
                    {
                        cache.Set($"beatmap_id_{id}", "not_found", TimeSpan.FromDays(1));
                    }
                    if (!string.IsNullOrWhiteSpace(checksum))
                    {
                        cache.Set($"beatmap_checksum_{checksum}", "not_found", TimeSpan.FromDays(1));
                    }
                    if (!string.IsNullOrWhiteSpace(filename))
                    {
                        cache.Set($"beatmap_filename_{filename}", "not_found", TimeSpan.FromDays(1));
                    }
                    return NotFound();
                }
                
                throw;
            }
            
            beatmap ??= response.ToEntity();
        }

        var banchoBeatmap = BanchoBeatmap.FromEntity(beatmap, true);        
        return Content(JsonSerializer.Serialize(banchoBeatmap, BanchoJson.Options), "application/json");
    }
}