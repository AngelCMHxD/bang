using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/beatmaps")]
public class BeatmapsController(BangDbContext db, IHttpClientFactory factory, IMemoryCache cache)
	: ControllerBase
{
	private async Task<Beatmap?> GetBeatmap(CancellationToken ct, int? id, string? checksum)
	{
		Beatmap? beatmap = null;

		if (!string.IsNullOrWhiteSpace(checksum))
			beatmap = await db
				.Beatmaps.Include(b => b.Beatmapset)
				.FirstOrDefaultAsync(b => b.Checksum == checksum, ct);

		if (beatmap is null && id.HasValue)
			beatmap = await db
				.Beatmaps.Include(b => b.Beatmapset)
				.FirstOrDefaultAsync(b => b.Id == id.Value, ct);

		return beatmap;
	}

	private bool TryGetValue(int? id, string? checksum, string? filename, out string? val)
	{
		return cache.TryGetValue("beatmap_id_" + id, out val)
			|| cache.TryGetValue("beatmap_checksum_" + checksum, out val)
			|| cache.TryGetValue("beatmap_filename_" + filename, out val);
	}

	async Task<Beatmap?> GetBeatmapEntity(
		CancellationToken ct,
		int? id,
		string? checksum,
		string? filename
	)
	{
		Beatmap? beatmap = await GetBeatmap(ct, id, checksum);

		if (beatmap != null)
			return beatmap;

		if (TryGetValue(id, checksum, filename, out var val) && val == "not_found")
			return null;

		BanchoBeatmap? response;
		try
		{
			HttpClient client = factory.CreateClient("osu");
			string arguments = "";

			if (!string.IsNullOrWhiteSpace(checksum))
				arguments = $"checksum={checksum}";
			else if (id.HasValue)
				arguments = $"id={id}";
			else if (string.IsNullOrWhiteSpace(filename))
				arguments = $"filename={Uri.EscapeDataString(filename)}";

			response = await client.GetFromJsonAsync<BanchoBeatmap>(
				$"beatmaps/lookup?{arguments}",
				BanchoJson.Options,
				cancellationToken: ct
			);

			BanchoBeatmapSet? set = await client.GetFromJsonAsync<BanchoBeatmapSet>(
				$"beatmapsets/{response.BeatmapsetId}",
				BanchoJson.Options,
				cancellationToken: ct
			);

			if (set == null)
				return response.ToEntity();

			var existingSet = await db
				.BeatmapSets.Include(s => s.Beatmaps)
				.FirstOrDefaultAsync(s => s.Id == set.Id, ct);

			if (existingSet != null)
				return existingSet.Beatmaps.FirstOrDefault(b => b.Id == response.Id)
					?? response.ToEntity();

			var setEntity = set.ToEntity();
			db.BeatmapSets.Add(setEntity);

			try
			{
				await db.SaveChangesAsync(ct);
				return await db
					.Beatmaps.Include(b => b.Beatmapset)
					.FirstAsync(b => b.Id == response.Id, ct);
			}
			catch (DbUpdateException)
			{
				db.ChangeTracker.Clear();
				return await db
					.Beatmaps.Include(b => b.Beatmapset)
					.FirstAsync(b => b.Id == response.Id, ct);
			}
		}
		catch (HttpRequestException ex)
		{
			if (ex.StatusCode != System.Net.HttpStatusCode.NotFound)
				throw;

			if (id.HasValue)
				cache.Set($"beatmap_id_{id}", "not_found", TimeSpan.FromDays(1));

			if (!string.IsNullOrWhiteSpace(checksum))
				cache.Set($"beatmap_checksum_{checksum}", "not_found", TimeSpan.FromDays(1));

			if (!string.IsNullOrWhiteSpace(filename))
				cache.Set($"beatmap_filename_{filename}", "not_found", TimeSpan.FromDays(1));

			return null;
		}
	}

	[HttpGet]
	public async Task<IActionResult> GetBeatmaps(
		[FromQuery(Name = "ids[]")] int[]? ids,
		CancellationToken ct
	)
	{
		if (ids is null || ids.Length == 0)
			return Content(
				JsonSerializer.Serialize(
					new { Beatmaps = Array.Empty<BanchoBeatmap>() },
					BanchoJson.Options
				),
				"application/json"
			);

		var beatmaps = await db
			.Beatmaps.AsNoTracking()
			.Include(b => b.Beatmapset)
			.Where(b => ids.Contains(b.Id))
			.ToListAsync(ct);

		var foundIds = beatmaps.Select(b => b.Id).ToHashSet();
		foreach (int id in ids.Distinct())
		{
			if (foundIds.Contains(id))
				continue;

			var fetched = await GetBeatmapEntity(ct, id, null, null);
			if (fetched is not null)
				beatmaps.Add(fetched);
		}

		return Content(
			JsonSerializer.Serialize(
				new
				{
					Beatmaps = beatmaps.Select(b => BanchoBeatmap.FromEntity(b, true)).ToArray(),
				},
				BanchoJson.Options
			),
			"application/json"
		);
	}

	[HttpGet("lookup")]
	public async Task<IActionResult> GetBeatmapset(
		CancellationToken ct,
		int? id,
		string? checksum,
		string? filename
	)
	{
		if (
			id.HasValue
			&& !string.IsNullOrWhiteSpace(checksum)
			&& string.IsNullOrWhiteSpace(filename)
		)
			return BadRequest(
				new
				{
					error = "invalid_request",
					message = "Must provide either id, checksum, or filename",
				}
			);

		Beatmap? beatmap = await GetBeatmapEntity(ct, id, checksum, filename);

		if (beatmap == null)
			return NotFound();

		var banchoBeatmap = BanchoBeatmap.FromEntity(beatmap, true);
		return Content(
			JsonSerializer.Serialize(banchoBeatmap, BanchoJson.Options),
			"application/json"
		);
	}
}
