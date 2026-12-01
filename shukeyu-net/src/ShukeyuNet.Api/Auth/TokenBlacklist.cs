using StackExchange.Redis;

namespace ShukeyuNet.Api.Auth;

/// <summary>JWT 登出黑名单与强制下线标记，对应 Java 版的 Redis Set / pwd_reset 前缀。</summary>
public sealed class TokenBlacklist(IConnectionMultiplexer redis)
{
    private const string BlacklistKey = "yuyue:jwt:blacklist";
    private const string ResetPrefix = "yuyue:jwt:pwd_reset:";

    private static readonly TimeSpan Ttl = TimeSpan.FromHours(72);

    public bool IsBlacklisted(string token) => redis.GetDatabase().SetContains(BlacklistKey, token);

    public void Revoke(string token)
    {
        var db = redis.GetDatabase();
        db.SetAdd(BlacklistKey, token);
        db.KeyExpire(BlacklistKey, Ttl);
    }

    public void MarkPasswordReset(long userId, DateTime issuedAt)
    {
        var db = redis.GetDatabase();
        var key = ResetPrefix + userId;
        db.StringSet(key, (new DateTimeOffset(issuedAt).ToUnixTimeSeconds() - 1).ToString(), Ttl);
    }

    public bool IsBeforeReset(long userId, DateTime issuedAt)
    {
        var raw = redis.GetDatabase().StringGet(ResetPrefix + userId);
        return raw.HasValue && long.TryParse(raw.ToString(), out var seconds) &&
               new DateTimeOffset(issuedAt).ToUnixTimeSeconds() < seconds;
    }
}
