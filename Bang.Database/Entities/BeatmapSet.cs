namespace Bang.Database.Entities;

public class BeatmapSet
{
    public string Artist { get; set; } = String.Empty;
    public string? ArtistUnicode { get; set; } = String.Empty;
    
    public string Cover { get; set; } = String.Empty;
    public string Cover2x { get; set; } = String.Empty;
    public string Card { get; set; } = String.Empty;
    public string Card2x { get; set; } = String.Empty;
    public string List { get; set; } = String.Empty;
    public string List2x { get; set; } = String.Empty;
    public string Slimcover { get; set; } = String.Empty;
    public string Slimcover2x { get; set; } = String.Empty;
    
    public string Creator { get; set; } = String.Empty;
    public int FavouriteCount { get; set; }
    public int Id { get; set; }
    public bool Nsfw { get; set; }
    public int Offset { get; set; }
    public int PlayCount { get; set; }
    public string PreviewUrl { get; set; } = String.Empty;
    public string Source { get; set; } = String.Empty;
    public int Status { get; set; }
    public bool Spotlight { get; set; }
    public string Title { get; set; } = String.Empty;
    public string? TitleUnicode { get; set; } = String.Empty;
    public int UserId { get; set; }
    public bool Video { get; set; }

    public List<Beatmap> Beatmaps { get; set; } = [];
    public string? Description { get; set; }
    
    
    public bool DownloadDisabled { get; set; }
    public string? MoreInformation { get; set; }
    public float? Bpm { get; set; }
    public bool CanBeHyped { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public bool DiscussionLocked { get; set; }
    public int? HypeCurrent { get; set; }
    public int? HypeRequired { get; set; }
    public bool IsScoreable { get; set; }
    public DateTimeOffset LastUpdated { get; set; }
    public string? LegacyThreadUrl { get; set; }
    public int? NominationsCurrent { get; set; }
    public int? NominationsRequired { get; set; }
    public DateTimeOffset? RankedDate { get; set; }
    public float Rating { get; set; }
    public bool Storyboard { get; set; }
    public DateTimeOffset? SubmittedDate { get; set; }
    public string Tags { get; set; } = String.Empty;
    public int? GenreId { get; set; }
    public int? LanguageId { get; set; }
    public int? TrackId { get; set; }
    
}