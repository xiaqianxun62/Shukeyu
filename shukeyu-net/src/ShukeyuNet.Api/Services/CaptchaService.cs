using System.Text;
using StackExchange.Redis;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>图形验证码：Redis 一次性消费，返回可直接用于 img src 的 data URL。</summary>
public sealed class CaptchaService(IConnectionMultiplexer redis, ILogger<CaptchaService> logger)
{
    private const string Prefix = "captcha:";
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public async Task<CaptchaResult> IssueAsync()
    {
        var chars = new char[4];
        for (var i = 0; i < chars.Length; i++) chars[i] = Alphabet[Random.Shared.Next(Alphabet.Length)];
        var code = new string(chars);
        var uuid = Guid.NewGuid().ToString("N");

        try
        {
            await redis.GetDatabase().StringSetAsync(Prefix + uuid, code, Ttl);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 验证码写入失败");
        }

        var svg = $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="120" height="42">
              <rect width="120" height="42" fill="#f4f1e8"/>
              <text x="12" y="30" font-family="monospace" font-size="24" font-weight="bold" fill="#14665b" letter-spacing="6">{code}</text>
            </svg>
            """;
        var image = "data:image/svg+xml;base64," +
                    Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        return new CaptchaResult(uuid, image);
    }

    public async Task VerifyAsync(string? uuid, string? code)
    {
        if (string.IsNullOrWhiteSpace(uuid) || string.IsNullOrWhiteSpace(code))
        {
            throw new BizException(ErrorCodes.ParamError, "图形验证码错误或已过期");
        }

        var key = Prefix + uuid.Trim();
        try
        {
            var db = redis.GetDatabase();
            var stored = await db.StringGetAsync(key);
            await db.KeyDeleteAsync(key);
            if (!stored.HasValue ||
                !string.Equals(stored.ToString(), code.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new BizException(ErrorCodes.ParamError, "图形验证码错误或已过期");
            }
        }
        catch (BizException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 验证码校验失败");
            throw new BizException(ErrorCodes.ParamError, "图形验证码服务不可用");
        }
    }
}
