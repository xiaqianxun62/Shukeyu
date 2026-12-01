using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>积分榜：Redis ZSet 热点读 + MySQL 分类积分回源，口径对齐 Java 三张榜。</summary>
public sealed class RankingService(AppDbContext db, IConnectionMultiplexer redis, ILogger<RankingService> logger)
{
    private const string KeySingles = "yuyue:ranking:elo";
    private const string KeyDoubles = "yuyue:ranking:elo:doubles";
    private const string KeyMixed = "yuyue:ranking:elo:mixed";

    public async Task<List<RankingItemDto>> TopAsync(int n, int category)
    {
        var limit = Math.Clamp(n, 1, 100);
        var scores = await ReadTopAsync(category, limit);
        if (scores.Count == 0)
        {
            await RebuildCategoryAsync(category);
            scores = await ReadTopAsync(category, limit);
        }
        if (scores.Count == 0) return [];

        var ids = scores.Select(x => x.UserId).ToList();
        var users = await db.Users.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x);
        var result = new List<RankingItemDto>();
        var rank = 1;
        foreach (var score in scores)
        {
            if (!users.TryGetValue(score.UserId, out var user)) continue;
            result.Add(new RankingItemDto(
                user.Id, DisplayName(user), score.Rating,
                Win(user, category), Loss(user, category), rank++, user.Avatar));
        }
        return result;
    }

    public async Task<string> RebuildAsync()
    {
        for (var category = 1; category <= 3; category++) await RebuildCategoryAsync(category);
        return "rebuilt";
    }

    public async Task UpdateScoreAsync(long userId, int category, int rating)
    {
        try
        {
            await redis.GetDatabase().SortedSetAddAsync(Key(category), userId.ToString(), rating);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 积分榜更新失败: {UserId}/{Category}", userId, category);
        }
    }

    private async Task<List<(long UserId, int Rating)>> ReadTopAsync(int category, int limit)
    {
        try
        {
            var entries = await redis.GetDatabase().SortedSetRangeByRankWithScoresAsync(
                Key(category), 0, limit - 1, Order.Descending);
            return entries.Select(x => (UserId: long.TryParse(x.Element.ToString(), out var id) ? id : 0,
                Rating: (int)Math.Round(x.Score))).Where(x => x.UserId > 0).ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 积分榜读取失败，回源数据库: {Category}", category);
            return await QueryFromDbAsync(category, limit);
        }
    }

    private async Task<List<(long UserId, int Rating)>> QueryFromDbAsync(int category, int limit)
    {
        var query = category switch
        {
            2 => db.Users.Where(x => x.DoublesWin + x.DoublesLoss > 0),
            3 => db.Users.Where(x => x.MixedWin + x.MixedLoss > 0),
            _ => db.Users.Where(x => x.SinglesWin + x.SinglesLoss > 0),
        };
        var rows = await query.OrderByDescending(RatingSelector(category)).ThenBy(x => x.Id).Take(limit).ToListAsync();
        return rows.Select(x => (x.Id, Rating(x, category))).ToList();
    }

    private async Task RebuildCategoryAsync(int category)
    {
        var rows = await QueryFromDbAsync(category, 10000);
        try
        {
            var dbRedis = redis.GetDatabase();
            var key = Key(category);
            await dbRedis.KeyDeleteAsync(key);
            foreach (var row in rows)
            {
                await dbRedis.SortedSetAddAsync(key, row.UserId.ToString(), row.Rating);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 积分榜重建失败: {Category}", category);
        }
    }

    private static System.Linq.Expressions.Expression<Func<UserEntity, int>> RatingSelector(int category) => category switch
    {
        2 => x => x.RatingDoubles,
        3 => x => x.RatingMixed,
        _ => x => x.RatingSingles,
    };

    private static string Key(int category) => category switch { 2 => KeyDoubles, 3 => KeyMixed, _ => KeySingles };

    private static int Rating(UserEntity user, int category) => category switch
    {
        2 => user.RatingDoubles,
        3 => user.RatingMixed,
        _ => user.RatingSingles,
    };

    private static int Win(UserEntity user, int category) => category switch
    {
        2 => user.DoublesWin,
        3 => user.MixedWin,
        _ => user.SinglesWin,
    };

    private static int Loss(UserEntity user, int category) => category switch
    {
        2 => user.DoublesLoss,
        3 => user.MixedLoss,
        _ => user.SinglesLoss,
    };

    private static string DisplayName(UserEntity user)
    {
        var preferNickname = user.NameDisplay != 0;
        var nickname = string.IsNullOrWhiteSpace(user.Nickname) ? null : user.Nickname.Trim();
        var name = string.IsNullOrWhiteSpace(user.Name) ? null : user.Name.Trim();
        if (preferNickname)
        {
            if (nickname is not null) return nickname;
            if (name is not null) return name;
        }
        else
        {
            if (name is not null) return name;
            if (nickname is not null) return nickname;
        }
        return "球友" + user.Id;
    }
}
