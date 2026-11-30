namespace Bang.Database;
using Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

public static class DbSeeder
{
    public static async Task SeedAsync(BangDbContext db)
    {
        if (await db.Users.AnyAsync())
            return;

        db.Users.Add(new User
        {
            Username = "System",
            CountryCode = "XX",
            IsBot = true
        });
        await db.SaveChangesAsync();

        var hasher = new PasswordHasher<User>();
        var devUser = new User
        {
            Username = "dev",
            CountryCode = "CO",
            Statistics = Enumerable.Range(0, 4).Select(rulesetId => new UserStatistic
            {
                RulesetId = rulesetId,
                PP = 1000,
                GlobalRank = 1,
                CountryRank = 1,
                Accuracy = 99.5,
                PlayCount = 100,
                SSCount = 1,
                SSPlusCount = 1,
                SCount = 1,
                SPlusCount = 1,
                ACount = 1,
                LevelCurrent = 2,
                LevelProgress = 1,
                MaxCombo = 100,
                RankedScore = 1000000,
                TotalScore = 1000000,
                TotalHits = 1000,
            }).ToList()
        };
        devUser.PasswordHash = hasher.HashPassword(devUser, "dev");

        db.Users.Add(devUser);
        await db.SaveChangesAsync();
    }
}