using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>首页看板显隐与 ELO 分段配置（对齐 Java DashboardConfigService）。</summary>
public sealed class DashboardConfigService(AppDbContext db)
{
    public async Task<DashboardConfigDto> GetAsync()
    {
        var config = await ConfigAsync();
        await EnsureBucketsAsync();
        var buckets = await BucketDtosAsync();
        return ToDto(config, buckets);
    }

    public async Task<List<EloBucket>> BucketsAsync()
    {
        await EnsureBucketsAsync();
        return await db.EloBuckets.OrderBy(x => x.Sort).ThenBy(x => x.Id).ToListAsync();
    }

    public async Task<DashboardConfigDto> UpdateAsync(DashboardConfigPatch? patch)
    {
        var config = await ConfigAsync();
        await EnsureBucketsAsync();

        if (patch is not null)
        {
            if (patch.ShowUsers.HasValue) config.ShowUsers = patch.ShowUsers.Value;
            if (patch.ShowGames.HasValue) config.ShowGames = patch.ShowGames.Value;
            if (patch.ShowMatches.HasValue) config.ShowMatches = patch.ShowMatches.Value;
            if (patch.ShowRegistrations.HasValue) config.ShowRegistrations = patch.ShowRegistrations.Value;
            if (patch.ShowLast7.HasValue) config.ShowLast7 = patch.ShowLast7.Value;
            if (patch.ShowRating.HasValue) config.ShowRating = patch.ShowRating.Value;

            if (patch.Buckets is not null)
            {
                var normalized = new List<(string Label, int? Min, int? Max)>();
                foreach (var item in patch.Buckets)
                {
                    if (item is null || string.IsNullOrWhiteSpace(item.Label)) continue;
                    if (item.MinRating.HasValue && item.MaxRating.HasValue && item.MinRating > item.MaxRating)
                    {
                        throw new BizException(ErrorCodes.ParamError, "分段下限不能大于上限：" + item.Label);
                    }
                    normalized.Add((item.Label.Trim(), item.MinRating, item.MaxRating));
                }

                foreach (var old in await db.EloBuckets.ToListAsync()) old.Deleted = true;
                for (var i = 0; i < normalized.Count; i++)
                {
                    db.EloBuckets.Add(new EloBucket
                    {
                        Label = normalized[i].Label,
                        MinRating = normalized[i].Min,
                        MaxRating = normalized[i].Max,
                        Sort = i,
                        CreateTime = DateTime.Now,
                    });
                }
            }
        }

        config.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToDto(config, await BucketDtosAsync());
    }

    private async Task<DashboardConfig> ConfigAsync()
    {
        var config = await db.DashboardConfigs.FirstOrDefaultAsync(x => x.Id == 1);
        if (config is not null) return config;

        config = new DashboardConfig { Id = 1, CreateTime = DateTime.Now, UpdateTime = DateTime.Now };
        db.DashboardConfigs.Add(config);
        await db.SaveChangesAsync();
        return config;
    }

    private async Task EnsureBucketsAsync()
    {
        if (await db.EloBuckets.AnyAsync()) return;

        db.EloBuckets.AddRange(
            new EloBucket { Label = "<1000", MaxRating = 999, Sort = 0, CreateTime = DateTime.Now },
            new EloBucket { Label = "1000-1199", MinRating = 1000, MaxRating = 1199, Sort = 1, CreateTime = DateTime.Now },
            new EloBucket { Label = "1200-1399", MinRating = 1200, MaxRating = 1399, Sort = 2, CreateTime = DateTime.Now },
            new EloBucket { Label = "≥1400", MinRating = 1400, Sort = 3, CreateTime = DateTime.Now });
        await db.SaveChangesAsync();
    }

    private async Task<List<BucketItemDto>> BucketDtosAsync() =>
        (await BucketsAsync())
            .Select(x => new BucketItemDto(x.Id, x.Label, x.MinRating, x.MaxRating, x.Sort))
            .ToList();

    private static DashboardConfigDto ToDto(DashboardConfig c, List<BucketItemDto> buckets) => new(
        c.ShowUsers, c.ShowGames, c.ShowMatches, c.ShowRegistrations, c.ShowLast7, c.ShowRating, buckets);
}
