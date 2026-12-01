using Bang.Database.Entities;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Users;

namespace Bang.Web.Mapping;

public static class UserMapping
{
    
    public static APIUser ToApiUser(this User user, string? ruleset)
    {
        switch (ruleset)
        {
            case "taiko":
                return user.ToApiUser(1);
            case "fruits":
                return user.ToApiUser(2);
            case "mania":
                return user.ToApiUser(3);
            default:
                return user.ToApiUser(0);
        }
    }
    
    public static APIUser ToApiUser(this User user, int ruleset)
    {
        UserStatistic? stats = user.Statistics.FirstOrDefault(s => s.RulesetId == ruleset);
        
        return new APIUser
        {
            Id = user.Id,
            Username = user.Username,
            CountryCode = Enum.TryParse<CountryCode>(user.CountryCode, true, out var countryCode) ? countryCode : CountryCode.Unknown,
            AvatarUrl = string.IsNullOrEmpty(user.AvatarUrl) ? "http://localhost:5252/avatars/default.png" : user.AvatarUrl,
            IsBot = user.IsBot,
            Statistics = stats?.ToUserStatistics() ?? EmptyStats(),
            IsSupporter = true
        };
    }
    
    public static UserStatistics ToUserStatistics(this UserStatistic stats)
    {
        return new UserStatistics
        {
            Level = new UserStatistics.LevelInfo()
            {
                Current = stats.LevelCurrent,
                Progress = stats.LevelProgress
            },
            PP = (decimal) stats.PP,
            GlobalRank = stats.GlobalRank,
            CountryRank = stats.CountryRank,
            RankedScore = stats.RankedScore,
            Accuracy = stats.Accuracy,
            PlayCount = stats.PlayCount,
            TotalScore = stats.TotalScore,
            TotalHits = (int) stats.TotalHits,
            MaxCombo = stats.MaxCombo,
            GradesCount = new UserStatistics.Grades()
            {
                SS = stats.SSCount,
                SSPlus = stats.SSPlusCount,
                S = stats.SCount,
                SPlus = stats.SPlusCount,
                A =  stats.ACount,
            },
        };
    }

    static UserStatistics EmptyStats()
    {
        return new UserStatistics()
        {
            Level = new UserStatistics.LevelInfo()
            {
                Current = 1,
                Progress = 0
            },
            GradesCount = new UserStatistics.Grades(),
        };
    }
}