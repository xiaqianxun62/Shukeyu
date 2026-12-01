using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>首页数据概览：总量、近 7 日对局与 ELO 分布，口径对齐 Java StatsService。</summary>
public sealed class StatsService(AppDbContext db, DashboardConfigService dashboard)
{
    public async Task<StatsOverviewDto> OverviewAsync()
    {
        var totalUsers = await db.Users.CountAsync();
        var totalGames = await db.Games.CountAsync();
        var totalMatches = await db.Matches.CountAsync();
        var totalRegistrations = await db.Registrations.CountAsync();

        var config = await dashboard.GetAsync();
        var ratings = await db.Users.Select(x => x.Rating).ToListAsync();
        var buckets = await dashboard.BucketsAsync();

        var last7Days = await Last7DaysAsync();
        var ratingBuckets = buckets
            .Select(bucket => new BucketCountDto(
                bucket.Label,
                ratings.Count(rating =>
                    (!bucket.MinRating.HasValue || rating >= bucket.MinRating.Value) &&
                    (!bucket.MaxRating.HasValue || rating <= bucket.MaxRating.Value))))
            .ToList();

        return new StatsOverviewDto(
            totalUsers,
            totalGames,
            totalMatches,
            totalRegistrations,
            last7Days,
            ratingBuckets,
            new Dictionary<string, bool>
            {
                ["users"] = config.ShowUsers,
                ["games"] = config.ShowGames,
                ["matches"] = config.ShowMatches,
                ["registrations"] = config.ShowRegistrations,
                ["last7"] = config.ShowLast7,
                ["rating"] = config.ShowRating,
            });
    }

    private async Task<List<DayCountDto>> Last7DaysAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = today.AddDays(-6).ToDateTime(TimeOnly.MinValue);
        var times = await db.Matches
            .Where(x => x.CreateTime >= start)
            .Select(x => x.CreateTime)
            .ToListAsync();

        var counts = times
            .GroupBy(x => x.ToString("MM-dd"))
            .ToDictionary(x => x.Key, x => (long)x.Count());

        return Enumerable.Range(0, 7)
            .Select(i => today.AddDays(i - 6))
            .Select(date => new DayCountDto(date.ToString("MM-dd"), counts.GetValueOrDefault(date.ToString("MM-dd"))))
            .ToList();
    }
}
