using System.Collections.Concurrent;

namespace Bang.Web.Services;

public class OsuFileCacheService(HttpClient httpClient)
{
	private readonly string _cacheDirectory = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
		"BangServer",
		"Cache",
		"Beatmaps"
	);
	private readonly ConcurrentDictionary<int, SemaphoreSlim> _downloadLocks = new();

	public async Task<string?> GetOsuFilePath(int beatmapId, CancellationToken ct)
	{
		Directory.CreateDirectory(_cacheDirectory);
		var filePath = Path.Combine(_cacheDirectory, $"{beatmapId}.osz");

		if (File.Exists(filePath))
			return filePath;

		var gate = _downloadLocks.GetOrAdd(beatmapId, _ => new SemaphoreSlim(1, 1));
		await gate.WaitAsync(ct);

		try
		{
			if (File.Exists(filePath)) // maybe another thread downloaded it while waiting
				return filePath;

			var downloadUrl = $"https://osu.ppy.sh/osu/{beatmapId}";
			var response = await httpClient.GetAsync(downloadUrl, ct);

			if (!response.IsSuccessStatusCode)
				throw new Exception($"Failed to download beatmap file: {response.ReasonPhrase}");

			await File.WriteAllTextAsync(
				$"{filePath}.tmp",
				await response.Content.ReadAsStringAsync(ct),
				ct
			);

			File.Move($"{filePath}.tmp", filePath, true);

			return filePath;
		}
		finally
		{
			gate.Release();
			_downloadLocks.TryRemove(beatmapId, out _);
		}
	}
}
