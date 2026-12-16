namespace Bang.Database;

using Entities;
using Microsoft.EntityFrameworkCore;

public class BangDbContext(DbContextOptions<BangDbContext> options) : DbContext(options)
{
	public DbSet<User> Users => Set<User>();
	public DbSet<UserStatistic> UserStatistics => Set<UserStatistic>();
	public DbSet<OAuthToken> OAuthTokens => Set<OAuthToken>();
	public DbSet<BeatmapSet> BeatmapSets => Set<BeatmapSet>();
	public DbSet<Beatmap> Beatmaps => Set<Beatmap>();
	public DbSet<Score> Scores => Set<Score>();
	public DbSet<ScoreToken> ScoreTokens => Set<ScoreToken>();
	public DbSet<Relationship> Relationships => Set<Relationship>();
	public DbSet<ChatChannel> ChatChannels => Set<ChatChannel>();
	public DbSet<ChatChannelUser> ChatChannelUsers => Set<ChatChannelUser>();
	public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
	public DbSet<UserFavouriteBeatmapSet> UserFavouriteBeatmapSets =>
		Set<UserFavouriteBeatmapSet>();
	public DbSet<RecentActivity> RecentActivities => Set<RecentActivity>();
	public DbSet<UserRankHistory> UserRankHistories => Set<UserRankHistory>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<User>(entity =>
		{
			entity.HasKey(u => u.Id);
			entity.Property(u => u.Username).HasMaxLength(32).IsRequired();
			entity.Property(u => u.CountryCode).HasMaxLength(7).IsRequired(); // "Unknown"...? I think it can be unknown...

			entity.HasIndex(u => u.Username).IsUnique();
			entity.HasIndex(u => u.OfficialOsuId).IsUnique();
		});

		modelBuilder.Entity<UserStatistic>(entity =>
		{
			entity.HasKey(s => new { s.UserId, s.RulesetId });

			entity
				.HasOne(s => s.User)
				.WithMany(u => u.Statistics)
				.HasForeignKey(s => s.UserId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<OAuthToken>(entity =>
		{
			entity.HasKey(t => t.Id);
			entity.Property(t => t.AccessToken).HasMaxLength(128).IsRequired();
			entity.Property(t => t.RefreshToken).HasMaxLength(128).IsRequired();

			entity.HasIndex(t => t.AccessToken).IsUnique();
			entity.HasIndex(t => t.RefreshToken).IsUnique();

			entity
				.HasOne(t => t.User)
				.WithMany(u => u.Tokens)
				.HasForeignKey(t => t.UserId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<BeatmapSet>(entity =>
		{
			entity.HasKey(s => s.Id);
			entity.Property(s => s.Id).ValueGeneratedNever();
			entity.HasIndex(s => s.UserId);
		});

		modelBuilder.Entity<Beatmap>(entity =>
		{
			entity.HasKey(b => b.Id);
			entity.Property(b => b.Id).ValueGeneratedNever();
			entity.HasIndex(b => b.Checksum);

			entity
				.HasOne(b => b.Beatmapset)
				.WithMany(s => s.Beatmaps)
				.HasForeignKey(b => b.BeatmapsetId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<Score>(entity =>
		{
			entity.HasKey(s => s.Id);
			entity.Property(s => s.Rank).HasMaxLength(4).IsRequired();
			entity.Property(s => s.ModsJson).HasColumnType("jsonb").IsRequired();
			entity.Property(s => s.StatisticsJson).HasColumnType("jsonb").IsRequired();
			entity.Property(s => s.MaximumStatisticsJson).HasColumnType("jsonb").IsRequired();

			entity.HasIndex(s => new
			{
				s.BeatmapId,
				s.RulesetId,
				s.Passed,
				s.TotalScore,
			});
			entity.HasIndex(s => s.UserId);
			entity.HasIndex(s => s.ModsAcronyms).HasMethod("gin");
			entity.HasIndex(s => new
			{
				s.BeatmapId,
				s.RulesetId,
				s.ModsAcronyms,
			});

			entity
				.HasOne(s => s.User)
				.WithMany()
				.HasForeignKey(s => s.UserId)
				.OnDelete(DeleteBehavior.Cascade);

			entity
				.HasOne(s => s.Beatmap)
				.WithMany()
				.HasForeignKey(s => s.BeatmapId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<ScoreToken>(entity =>
		{
			entity.HasKey(t => t.Id);
			entity.HasIndex(t => new { t.UserId, t.BeatmapId });

			entity
				.HasOne(t => t.User)
				.WithMany()
				.HasForeignKey(t => t.UserId)
				.OnDelete(DeleteBehavior.Cascade);

			entity
				.HasOne(t => t.Beatmap)
				.WithMany()
				.HasForeignKey(t => t.BeatmapId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<Relationship>(entity =>
		{
			entity.HasKey(r => new { r.UserId, r.TargetId });

			entity
				.HasOne(r => r.User)
				.WithMany()
				.HasForeignKey(r => r.UserId)
				.OnDelete(DeleteBehavior.Cascade);

			entity
				.HasOne(r => r.Target)
				.WithMany()
				.HasForeignKey(r => r.TargetId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<ChatChannel>(entity =>
		{
			entity.HasKey(c => c.Id);
		});

		modelBuilder.Entity<ChatChannelUser>(entity =>
		{
			entity.HasKey(c => new { c.ChannelId, c.UserId });
		});

		modelBuilder.Entity<ChatMessage>(entity =>
		{
			entity.HasKey(c => c.Id);
			entity.HasIndex(c => c.ChatChannelId);
			entity.HasIndex(c => c.SenderId);
		});

		modelBuilder.Entity<UserFavouriteBeatmapSet>(entity =>
		{
			entity.HasKey(f => new { f.UserId, f.BeatmapSetId });

			entity
				.HasOne(f => f.User)
				.WithMany()
				.HasForeignKey(f => f.UserId)
				.OnDelete(DeleteBehavior.Cascade);

			entity
				.HasOne(f => f.BeatmapSet)
				.WithMany()
				.HasForeignKey(f => f.BeatmapSetId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		modelBuilder.Entity<RecentActivity>(entity =>
		{
			entity.HasKey(r => r.Id);
			entity.HasIndex(r => new { r.UserId, r.CreatedAt });
		});

		modelBuilder.Entity<UserRankHistory>(entity =>
		{
			entity.HasKey(u => new
			{
				u.UserId,
				u.RulesetId,
				u.Date,
			});
		});
	}
}
