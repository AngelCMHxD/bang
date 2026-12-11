using System.Security.Claims;
using System.Text.Json;
using Bang.Database;
using Bang.Database.Entities;
using Bang.Web.Mapping.BanchoAPI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Bang.Web.Controllers;

[ApiController]
[Route("api/v2/beatmapsets")]
public class BeatmapsetsController(BangDbContext db, IHttpClientFactory factory, IMemoryCache cache)
	: ControllerBase
{
	private int GetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!;
		return int.Parse(id);
	}

	private int? TryGetCurrentUserId()
	{
		var id = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
		return int.TryParse(id, out int parsed) ? parsed : null;
	}

	[HttpGet("search")]
	public async Task<IActionResult> SearchBeatmapsets(CancellationToken ct)
	{
		HttpClient client = factory.CreateClient("osu");
		HttpResponseMessage response = await client.GetAsync(
			$"beatmapsets/search{Request.QueryString}",
			ct
		);
		string body = await response.Content.ReadAsStringAsync(ct);

		return new ContentResult
		{
			Content = body,
			ContentType = "application/json",
			StatusCode = (int)response.StatusCode,
		};
	}

	[HttpGet("{id:int}/download")]
	public IActionResult DownloadBeatmapset(int id, int noVideo = 0)
	{
		return Redirect($"https://catboy.best/d/{id}{(noVideo == 1 ? "n" : "")}");
	}

	[HttpGet("{id:int}")]
	public async Task<IActionResult> GetBeatmapset(int id, CancellationToken ct)
	{
		var beatmapset = await db
			.BeatmapSets.Include(s => s.Beatmaps)
			.FirstOrDefaultAsync(s => s.Id == id, ct);

		beatmapset ??= await FetchBeatmapset(id, ct);

		if (beatmapset == null)
			return NotFound();

		var userId = TryGetCurrentUserId();
		var hasFavourited = false;

		if (userId.HasValue)
		{
			hasFavourited = await db.UserFavouriteBeatmapSets.AnyAsync(
				f => f.BeatmapSetId == id && f.UserId == userId.Value,
				ct
			);
		}

		beatmapset.FavouriteCount += await db.UserFavouriteBeatmapSets.CountAsync(
			f => f.BeatmapSetId == beatmapset.Id,
			ct
		);

		var banchoBeatmapset = BanchoBeatmapSet.FromEntity(
			beatmapset,
			hasFavourited: hasFavourited
		);

		return Content(
			JsonSerializer.Serialize(banchoBeatmapset, BanchoJson.Options),
			"application/json"
		);
	}

	private async Task<BeatmapSet?> FetchBeatmapset(
		int id,
		CancellationToken ct,
		bool isBeatmapId = false
	)
	{
		var prefix = isBeatmapId ? "beatmap_" : "beatmapset_";

		if (cache.TryGetValue(prefix + id, out string? val))
			if (val == "not_found")
				return null;

		BanchoBeatmapSet? response;
		try
		{
			HttpClient client = factory.CreateClient("osu");
			response = await client.GetFromJsonAsync<BanchoBeatmapSet>(
				isBeatmapId ? $"beatmapsets/lookup?beatmap_id={id}" : $"beatmapsets/{id}",
				BanchoJson.Options,
				cancellationToken: ct
			);
		}
		catch (HttpRequestException ex)
		{
			if (ex.StatusCode != System.Net.HttpStatusCode.NotFound)
				throw;
			cache.Set($"{prefix}{id}", "not_found", TimeSpan.FromDays(1));
			return null;
		}

		if (response == null)
		{
			cache.Set($"{prefix}{id}", "not_found", TimeSpan.FromDays(1));
			return null;
		}

		var beatmapset = response.ToEntity();
		db.BeatmapSets.Add(beatmapset);
		try
		{
			await db.SaveChangesAsync(ct);
		}
		catch (DbUpdateException)
		{
			db.ChangeTracker.Clear();
			beatmapset = await db
				.BeatmapSets.Include(s => s.Beatmaps)
				.FirstAsync(s => s.Id == response.Id, ct);
		}

		return beatmapset;
	}

	[HttpGet("lookup")]
	public async Task<IActionResult> LookupBeatmapset(
		[FromQuery(Name = "beatmap_id")] int? beatmapId,
		CancellationToken ct
	)
	{
		if (beatmapId is null)
			return NotFound();

		var beatmapset = await db
			.BeatmapSets.Include(s => s.Beatmaps)
			.FirstOrDefaultAsync(s => s.Beatmaps.Any(b => b.Id == beatmapId), ct);

		beatmapset ??= await FetchBeatmapset(beatmapId ?? 0, ct, true);

		if (beatmapset == null)
			return NotFound();

		var userId = TryGetCurrentUserId();
		var hasFavourited = false;

		if (userId.HasValue)
		{
			hasFavourited = await db.UserFavouriteBeatmapSets.AnyAsync(
				f => f.BeatmapSetId == beatmapset.Id && f.UserId == userId.Value,
				ct
			);
		}

		beatmapset.FavouriteCount += await db.UserFavouriteBeatmapSets.CountAsync(
			f => f.BeatmapSetId == beatmapset.Id,
			ct
		);

		var banchoBeatmapset = BanchoBeatmapSet.FromEntity(
			beatmapset,
			hasFavourited: hasFavourited
		);

		return Content(
			JsonSerializer.Serialize(banchoBeatmapset, BanchoJson.Options),
			"application/json"
		);
	}

	[Authorize]
	[HttpPost("{id:int}/favourites")]
	public async Task<IActionResult> FavouriteBeatmapset(
		[FromForm] string action,
		int id,
		CancellationToken ct
	)
	{
		var beatmapset = await db.BeatmapSets.FirstOrDefaultAsync(s => s.Id == id, ct)
			?? await FetchBeatmapset(id, ct);

		if (beatmapset is null)
			return NotFound();

		var userId = GetCurrentUserId();

		if (action == "favourite")
		{
			var userFavourite = new UserFavouriteBeatmapSet()
			{
				BeatmapSetId = id,
				UserId = userId,
			};

			var exists = await db.UserFavouriteBeatmapSets.AnyAsync(
				f => f.BeatmapSetId == id && f.UserId == userId,
				ct
			);

			if (exists)
				return Ok();

			await db.UserFavouriteBeatmapSets.AddAsync(userFavourite, ct);
			await db.SaveChangesAsync(ct);
		}
		else if (action == "unfavourite")
		{
			var userFavourite = await db.UserFavouriteBeatmapSets.FirstOrDefaultAsync(
				f => f.BeatmapSetId == id && f.UserId == userId,
				ct
			);

			if (userFavourite is not null)
			{
				db.UserFavouriteBeatmapSets.Remove(userFavourite);
				await db.SaveChangesAsync(ct);
			}
		}
		else
		{
			return BadRequest(new { error = "Invalid action" });
		}

		return Ok();
	}
}
