namespace Bang.Web;

public class StorageOptions
{
	public const string SectionName = "Storage";

	public string? DataRoot { get; set; }
	public string? CacheRoot { get; set; }

	public string ResolvedDataRoot =>
		string.IsNullOrWhiteSpace(DataRoot)
			? Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"BangServer",
				"Data"
			)
			: DataRoot;

	public string ResolvedCacheRoot =>
		string.IsNullOrWhiteSpace(CacheRoot)
			? Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"BangServer",
				"Cache"
			)
			: CacheRoot;

	public string ReplayDirectory => Path.Combine(ResolvedDataRoot, "Replays");
	public string BeatmapCacheDirectory => Path.Combine(ResolvedCacheRoot, "Beatmaps");
}
