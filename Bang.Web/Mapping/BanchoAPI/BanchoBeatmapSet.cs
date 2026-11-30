using System.Text.Json;
using System.Text.Json.Serialization;
using Bang.Database.Entities;

namespace Bang.Web.Mapping.BanchoAPI;

public static class BanchoJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };
}

public class BanchoBeatmapSet
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Artist { get; set; } = string.Empty;
    public string? ArtistUnicode { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? TitleUnicode { get; set; }
    public string Creator { get; set; } = string.Empty;

    public BanchoCovers? Covers { get; set; }
    public int Ranked { get; set; }
    public float? Bpm { get; set; }
    public int Offset { get; set; }
    public int FavouriteCount { get; set; }
    public int PlayCount { get; set; }
    public float Rating { get; set; }
    public string PreviewUrl { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public BanchoDescription? Description { get; set; }

    public bool Nsfw { get; set; }
    public bool Spotlight { get; set; }
    public bool Video { get; set; }
    public bool Storyboard { get; set; }
    public bool CanBeHyped { get; set; }
    public bool DiscussionLocked { get; set; }
    public bool IsScoreable { get; set; }

    public BanchoAvailability? Availability { get; set; }
    public BanchoRange? Hype { get; set; }
    public BanchoRange? NominationsSummary { get; set; }
    public BanchoId? Genre { get; set; }
    public BanchoId? Language { get; set; }
    public int? TrackId { get; set; }
    public string? LegacyThreadUrl { get; set; }

    public DateTimeOffset? SubmittedDate { get; set; }
    public DateTimeOffset? RankedDate { get; set; }
    public DateTimeOffset LastUpdated { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<BanchoBeatmap>? Beatmaps { get; set; } = [];
    
    public BeatmapSet ToEntity() => new()
    {
        Id = Id,
        UserId = UserId,
        Artist = Artist,
        ArtistUnicode = ArtistUnicode ?? Artist,
        Title = Title,
        TitleUnicode = TitleUnicode ?? Title,
        Creator = Creator,

        Cover = Covers?.Cover ?? string.Empty,
        Cover2x = Covers?.Cover2x ?? string.Empty,
        Card = Covers?.Card ?? string.Empty,
        Card2x = Covers?.Card2x ?? string.Empty,
        List = Covers?.List ?? string.Empty,
        List2x = Covers?.List2x ?? string.Empty,
        Slimcover = Covers?.Slimcover ?? string.Empty,
        Slimcover2x = Covers?.Slimcover2x ?? string.Empty,

        Status = Ranked,
        Bpm = Bpm,
        Offset = Offset,
        FavouriteCount = FavouriteCount,
        PlayCount = PlayCount,
        Rating = Rating,
        PreviewUrl = (PreviewUrl?.StartsWith("//") == true ? $"https:{PreviewUrl}" : PreviewUrl) ?? string.Empty,
        Source = Source,
        Tags = Tags,
        Description = Description?.Description,

        Nsfw = Nsfw,
        Spotlight = Spotlight,
        Video = Video,
        Storyboard = Storyboard,
        CanBeHyped = CanBeHyped,
        DiscussionLocked = DiscussionLocked,
        IsScoreable = IsScoreable,

        DownloadDisabled = Availability?.DownloadDisabled ?? false,
        MoreInformation = Availability?.MoreInformation,
        HypeCurrent = Hype?.Current,
        HypeRequired = Hype?.Required,
        NominationsCurrent = NominationsSummary?.Current,
        NominationsRequired = NominationsSummary?.Required,

        GenreId = Genre?.Id,
        LanguageId = Language?.Id,
        TrackId = TrackId,
        LegacyThreadUrl = LegacyThreadUrl,

        SubmittedDate = SubmittedDate,
        RankedDate = RankedDate,
        LastUpdated = LastUpdated,
        DeletedAt = DeletedAt,

        Beatmaps = Beatmaps?.Select(b => b.ToEntity(Id)).ToList() ?? []
    };
    
    public string Status { get; set; } = string.Empty;

    public static BanchoBeatmapSet FromEntity(BeatmapSet set, bool includeBeatmaps = true) => new()
    {
        Id = set.Id,
        UserId = set.UserId,
        Artist = set.Artist,
        ArtistUnicode = set.ArtistUnicode,
        Title = set.Title,
        TitleUnicode = set.TitleUnicode,
        Creator = set.Creator,

        Covers = new BanchoCovers
        {
            Cover = set.Cover,
            Cover2x = set.Cover2x,
            Card = set.Card,
            Card2x = set.Card2x,
            List = set.List,
            List2x = set.List2x,
            Slimcover = set.Slimcover,
            Slimcover2x = set.Slimcover2x
        },

        Status = ToStatusString(set.Status),
        Ranked = set.Status,
        Bpm = set.Bpm,
        Offset = set.Offset,
        FavouriteCount = set.FavouriteCount,
        PlayCount = set.PlayCount,
        Rating = set.Rating,
        PreviewUrl = set.PreviewUrl,
        Source = set.Source,
        Tags = set.Tags,
        Description = set.Description is null ? null : new BanchoDescription { Description = set.Description },

        Nsfw = set.Nsfw,
        Spotlight = set.Spotlight,
        Video = set.Video,
        Storyboard = set.Storyboard,
        CanBeHyped = set.CanBeHyped,
        DiscussionLocked = set.DiscussionLocked,
        IsScoreable = set.IsScoreable,

        Availability = new BanchoAvailability
        {
            DownloadDisabled = set.DownloadDisabled,
            MoreInformation = set.MoreInformation
        },
        Hype = set.HypeCurrent is not null && set.HypeRequired is not null
            ? new BanchoRange { Current = set.HypeCurrent.Value, Required = set.HypeRequired.Value }
            : null,
        NominationsSummary = set.NominationsCurrent is not null && set.NominationsRequired is not null
            ? new BanchoRange { Current = set.NominationsCurrent.Value, Required = set.NominationsRequired.Value }
            : null,

        Genre = set.GenreId is not null ? new BanchoId { Id = set.GenreId.Value } : null,
        Language = set.LanguageId is not null ? new BanchoId { Id = set.LanguageId.Value } : null,
        TrackId = set.TrackId,
        LegacyThreadUrl = set.LegacyThreadUrl,

        SubmittedDate = set.SubmittedDate,
        RankedDate = set.RankedDate,
        LastUpdated = set.LastUpdated,
        DeletedAt = set.DeletedAt,

        Beatmaps = includeBeatmaps
            ? set.Beatmaps.Select(b => BanchoBeatmap.FromEntity(b)).ToList()
            : null
    };

    internal static string ToStatusString(int status) => status switch
    {
        -2 => "graveyard",
        -1 => "wip",
        0 => "pending",
        1 => "ranked",
        2 => "approved",
        3 => "qualified",
        4 => "loved",
        _ => "graveyard"
    };
}

public class BanchoBeatmap
{
    public int Id { get; set; }
    public int BeatmapsetId { get; set; }
    public int UserId { get; set; }
    public string Version { get; set; } = string.Empty;
    public string? Checksum { get; set; }

    public int ModeInt { get; set; }
    public int Ranked { get; set; }
    public float DifficultyRating { get; set; }
    public int TotalLength { get; set; }
    public int HitLength { get; set; }
    public float? Bpm { get; set; }
    public int? MaxCombo { get; set; }

    public float Cs { get; set; }
    public float Ar { get; set; }
    public float Accuracy { get; set; }
    public float Drain { get; set; }

    public int CountCircles { get; set; }
    public int CountSliders { get; set; }
    public int CountSpinners { get; set; }

    public bool Convert { get; set; }
    public bool IsScoreable { get; set; }
    public int Passcount { get; set; }
    public int Playcount { get; set; }
    public string Url { get; set; } = string.Empty;

    public DateTimeOffset? LastUpdated { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public BanchoFailtimes? Failtimes { get; set; }
    
    public Beatmap ToEntity(int? beatmapsetId = null) => new()
    {
        Id = Id,
        BeatmapsetId = beatmapsetId ?? BeatmapsetId,
        UserId = UserId,
        Version = Version,
        Checksum = Checksum,

        Mode = ModeInt,
        Status = Ranked,
        DifficultyRating = DifficultyRating,
        TotalLength = TotalLength,
        HitLength = HitLength,
        Bpm = Bpm,
        MaxCombo = MaxCombo,

        Cs = Cs,
        Ar = Ar,
        Accuracy = Accuracy,
        Drain = Drain,

        CountCircles = CountCircles,
        CountSliders = CountSliders,
        CountSpinners = CountSpinners,

        Convert = Convert,
        IsScoreable = IsScoreable,
        PassCount = Passcount,
        PlayCount = Playcount,
        Url = Url,

        LastUpdated = LastUpdated,
        DeletedAt = DeletedAt,
        ExitTimes = Failtimes?.Exit,
        FailTimes = Failtimes?.Fail
    };
    
    public string Mode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BanchoBeatmapSet? Beatmapset { get; set; }

    public static BanchoBeatmap FromEntity(Beatmap map, bool includeSet = false) => new()
    {
        Id = map.Id,
        BeatmapsetId = map.BeatmapsetId,
        UserId = map.UserId,
        Version = map.Version,
        Checksum = map.Checksum,

        Mode = map.Mode switch { 1 => "taiko", 2 => "fruits", 3 => "mania", _ => "osu" },
        ModeInt = map.Mode,
        Status = BanchoBeatmapSet.ToStatusString(map.Status),
        Ranked = map.Status,
        DifficultyRating = map.DifficultyRating,
        TotalLength = map.TotalLength,
        HitLength = map.HitLength,
        Bpm = map.Bpm,
        MaxCombo = map.MaxCombo,

        Cs = map.Cs,
        Ar = map.Ar,
        Accuracy = map.Accuracy,
        Drain = map.Drain,

        CountCircles = map.CountCircles,
        CountSliders = map.CountSliders,
        CountSpinners = map.CountSpinners,

        Convert = map.Convert,
        IsScoreable = map.IsScoreable,
        Passcount = map.PassCount,
        Playcount = map.PlayCount,
        Url = map.Url,

        LastUpdated = map.LastUpdated,
        DeletedAt = map.DeletedAt,
        Failtimes = map.ExitTimes is not null || map.FailTimes is not null
            ? new BanchoFailtimes { Exit = map.ExitTimes, Fail = map.FailTimes }
            : null,

        Beatmapset = includeSet && map.Beatmapset is not null
            ? BanchoBeatmapSet.FromEntity(map.Beatmapset, includeBeatmaps: false)
            : null
    };
}

public class BanchoCovers
{
    public string Cover { get; set; } = string.Empty;
    [JsonPropertyName("cover@2x")] public string Cover2x { get; set; } = string.Empty;
    public string Card { get; set; } = string.Empty;
    [JsonPropertyName("card@2x")] public string Card2x { get; set; } = string.Empty;
    public string List { get; set; } = string.Empty;
    [JsonPropertyName("list@2x")] public string List2x { get; set; } = string.Empty;
    public string Slimcover { get; set; } = string.Empty;
    [JsonPropertyName("slimcover@2x")] public string Slimcover2x { get; set; } = string.Empty;
}

public class BanchoAvailability
{
    public bool DownloadDisabled { get; set; }
    public string? MoreInformation { get; set; }
}

public class BanchoRange
{
    public int Current { get; set; }
    public int Required { get; set; }
}

public class BanchoId
{
    public int Id { get; set; }
}

public class BanchoDescription
{
    public string? Description { get; set; }
}

public class BanchoFailtimes
{
    public int[]? Exit { get; set; }
    public int[]? Fail { get; set; }
}