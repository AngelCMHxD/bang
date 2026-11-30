namespace Bang.Database;

using Entities;
using Microsoft.EntityFrameworkCore;

public class BangDbContext(DbContextOptions<BangDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserStatistic> UserStatistics => Set<UserStatistic>();
    public DbSet<OAuthToken> OAuthTokens => Set<OAuthToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Username).HasMaxLength(32).IsRequired();
            entity.Property(u => u.CountryCode).HasMaxLength(2).IsRequired();

            entity.HasIndex(u => u.Username).IsUnique();
            entity.HasIndex(u => u.OfficialOsuId).IsUnique();
        });

        modelBuilder.Entity<UserStatistic>(entity =>
        {
            entity.HasKey(s => new { s.UserId, s.RulesetId });

            entity.HasOne(s => s.User)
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

            entity.HasOne(t => t.User)
                .WithMany(u => u.Tokens)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}