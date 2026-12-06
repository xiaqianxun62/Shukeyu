using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using ShukeyuNet.Api.Data;

namespace ShukeyuNet.Api.Auth;

public sealed class PermissionService(
    AppDbContext db,
    IConnectionMultiplexer redis,
    ILogger<PermissionService> logger)
{
    public const string ManageSettings = "settings:manage";
    public const string ManageUsers = "user:manage";
    public const string ManageGames = "game:manage";
    public const string ManageRotation = "rotation:manage";
    public const string ManageTournament = "tournament:manage";
    public const string ManageCourt = "court:manage";
    public const string ManageVerification = "verify:manage";
    public const string ViewLogs = "log:view";
    public const string ManageFees = "fee:manage";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);

    public async Task<IReadOnlyList<string>> GetCodesAsync(long userId)
    {
        var cacheKey = $"yuyue:rbac:perm:{userId}";
        try
        {
            var cached = await redis.GetDatabase().StringGetAsync(cacheKey);
            if (cached.HasValue)
            {
                var raw = cached.ToString();
                return string.IsNullOrEmpty(raw) ? [] : raw.Split(',', StringSplitOptions.RemoveEmptyEntries);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 权限缓存读取失败，回源数据库: {UserId}", userId);
        }

        var codes = await (from ur in db.UserRoles
                           join rp in db.RolePermissions on ur.RoleId equals rp.RoleId
                           join p in db.Permissions on rp.PermissionId equals p.Id
                           where ur.UserId == userId
                           select p.Code).Distinct().ToListAsync();

        try
        {
            await redis.GetDatabase().StringSetAsync(cacheKey, string.Join(',', codes), CacheTtl);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 权限缓存写入失败: {UserId}", userId);
        }
        return codes;
    }

    public async Task RequireAsync(long userId, string code)
    {
        var codes = await GetCodesAsync(userId);
        if (!codes.Contains(code))
        {
            throw new Common.BizException(Common.ErrorCodes.Forbidden, "无权限");
        }
    }

    public async Task InvalidateAsync(long userId)
    {
        try
        {
            await redis.GetDatabase().KeyDeleteAsync($"yuyue:rbac:perm:{userId}");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 权限缓存删除失败: {UserId}", userId);
        }
    }
}
