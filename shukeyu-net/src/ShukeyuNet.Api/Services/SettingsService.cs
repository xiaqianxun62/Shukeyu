using System.Text.Json;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Configuration;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>站点可配置文案：沿用 Java 版 Redis Hash 键，保证两端数据互通。</summary>
public sealed class SettingsService(
    IConnectionMultiplexer redis,
    PhotoUploadService imageUploader,
    IOptions<AppOptions> options,
    ILogger<SettingsService> logger)
{
    private const string KeyHomePoem = "yuyue:settings:home_poem";
    private const string KeyHomeNotice = "yuyue:settings:home_notice";
    private const string KeyFooter = "yuyue:settings:footer";
    private const string KeyClubCulture = "yuyue:settings:club_culture";
    private const string KeyCultureTimeline = "yuyue:settings:culture_timeline";
    private static readonly TimeSpan Ttl = TimeSpan.FromDays(90);

    private static readonly Dictionary<string, string> DefaultHomePoem = new()
    {
        ["line1"] = "无言独上西楼，月如钩，",
        ["line2"] = "寂寞梧桐深院锁清秋。",
        ["source"] = "—— 五代 · 李煜《相见欢》",
    };

    private static readonly Dictionary<string, string> DefaultHomeNotice = new()
    {
        ["enabled"] = "0",
        ["title"] = "公告",
        ["content"] = "",
        ["version"] = "1",
        ["frequency"] = "daily",
        ["bgColor"] = "#fffdf8",
        ["titleColor"] = "#22312a",
        ["contentColor"] = "#5a726d",
        ["btnBgColor"] = "#14665b",
        ["btnTextColor"] = "#ffffff",
        ["width"] = "420",
        ["height"] = "0",
        ["titleSize"] = "20",
        ["contentSize"] = "15",
        ["btnSize"] = "15",
        ["mediaType"] = "",
        ["mediaUrl"] = "",
    };

    private static readonly Dictionary<string, string> DefaultFooter = new()
    {
        ["text"] = "by 2026@千巽",
    };

    private static readonly Dictionary<string, string> DefaultClubCulture = new()
    {
        ["enabled"] = "0",
        ["title"] = "数科羽俱乐部",
        ["slogan"] = "",
        ["intro"] = "",
        ["values"] = "",
        ["photos"] = "",
    };

    private static readonly HashSet<string> VideoExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".webm", ".ogg", ".mov", ".avi" };

    public Task<Dictionary<string, string>> GetHomePoemAsync() => ReadHashAsync(KeyHomePoem, DefaultHomePoem);

    public async Task<Dictionary<string, string>> UpdateHomePoemAsync(Dictionary<string, string>? patch)
    {
        var baseMap = new Dictionary<string, string>(await GetHomePoemAsync());
        if (patch is not null)
        {
            foreach (var key in DefaultHomePoem.Keys)
            {
                if (patch.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                {
                    baseMap[key] = value.Trim();
                }
            }
        }
        await WriteHashAsync(KeyHomePoem, baseMap);
        return baseMap;
    }

    public Task<Dictionary<string, string>> GetHomeNoticeAsync() => ReadHashAsync(KeyHomeNotice, DefaultHomeNotice);

    public async Task<Dictionary<string, string>> UpdateHomeNoticeAsync(Dictionary<string, string>? patch)
    {
        var baseMap = new Dictionary<string, string>(await GetHomeNoticeAsync());
        var changed = false;

        if (patch is not null)
        {
            if (patch.TryGetValue("mediaType", out var mediaType))
            {
                var normalized = string.IsNullOrWhiteSpace(mediaType) ? "" : mediaType.Trim();
                if (normalized != baseMap["mediaType"])
                {
                    baseMap["mediaType"] = normalized;
                    changed = true;
                }
                if (normalized.Length == 0 && baseMap["mediaUrl"].Length > 0)
                {
                    baseMap["mediaUrl"] = "";
                    changed = true;
                }
            }

            foreach (var key in DefaultHomeNotice.Keys)
            {
                if (key is "version" or "mediaType") continue;
                if (!patch.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value)) continue;
                var trimmed = value.Trim();
                if (trimmed == baseMap[key]) continue;
                baseMap[key] = trimmed;
                changed = true;
            }
        }

        if (changed)
        {
            var version = 1;
            if (!int.TryParse(baseMap.GetValueOrDefault("version"), out version)) version = 1;
            baseMap["version"] = (version + 1).ToString();
        }

        await WriteHashAsync(KeyHomeNotice, baseMap);
        return baseMap;
    }

    public Task<Dictionary<string, string>> GetFooterAsync() => ReadHashAsync(KeyFooter, DefaultFooter);

    public async Task<Dictionary<string, string>> UpdateFooterAsync(Dictionary<string, string>? patch)
    {
        var baseMap = new Dictionary<string, string>(await GetFooterAsync());
        if (patch is not null)
        {
            foreach (var key in DefaultFooter.Keys)
            {
                if (patch.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                {
                    baseMap[key] = value.Trim();
                }
            }
        }
        await WriteHashAsync(KeyFooter, baseMap);
        return baseMap;
    }

    public Task<Dictionary<string, string>> GetClubCultureAsync() => ReadHashAsync(KeyClubCulture, DefaultClubCulture);

    public async Task<Dictionary<string, string>> UpdateClubCultureAsync(Dictionary<string, string>? patch)
    {
        var baseMap = new Dictionary<string, string>(await GetClubCultureAsync());
        if (patch is not null)
        {
            if (patch.TryGetValue("enabled", out var enabled))
            {
                baseMap["enabled"] = enabled == "1" ? "1" : "0";
            }
            if (patch.TryGetValue("photos", out var photos))
            {
                baseMap["photos"] = (photos ?? "").Trim();
            }
            foreach (var key in DefaultClubCulture.Keys)
            {
                if (key is "enabled" or "photos") continue;
                if (patch.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                {
                    baseMap[key] = value.Trim();
                }
            }
        }
        await WriteHashAsync(KeyClubCulture, baseMap);
        return baseMap;
    }

    public async Task<string> GetCultureTimelineItemsAsync()
    {
        try
        {
            var raw = await redis.GetDatabase().StringGetAsync(KeyCultureTimeline);
            return raw.HasValue && !string.IsNullOrWhiteSpace(raw.ToString()) ? raw.ToString()! : "[]";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 时间线配置读取失败，返回空数组");
            return "[]";
        }
    }

    public async Task<string> UpdateCultureTimelineItemsAsync(string? items)
    {
        var value = string.IsNullOrWhiteSpace(items) ? "[]" : items.Trim();
        try
        {
            using var document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new BizException(ErrorCodes.ParamError, "时间线数据必须是 JSON 数组");
            }
        }
        catch (JsonException)
        {
            throw new BizException(ErrorCodes.ParamError, "时间线数据格式不合法");
        }

        try
        {
            await redis.GetDatabase().StringSetAsync(KeyCultureTimeline, value, Ttl);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 时间线配置写入失败");
        }
        return value;
    }

    public async Task<NoticeMediaDto> UploadNoticeMediaAsync(IFormFile file)
    {
        if (file is null || file.Length == 0)
        {
            throw new BizException(ErrorCodes.ParamError, "文件不能为空");
        }
        if (file.Length > options.Value.Upload.MaxSize)
        {
            throw new BizException(ErrorCodes.ParamError, "文件大小超过限制");
        }

        var contentType = file.ContentType ?? "";
        var extension = Path.GetExtension(file.FileName);
        if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            var url = await imageUploader.UploadAsync(file, "notice");
            return new NoticeMediaDto("image", url);
        }

        if (!contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ||
            !VideoExtensions.Contains(extension))
        {
            throw new BizException(ErrorCodes.ParamError, "仅支持图片或 mp4/webm/ogg/mov/avi 视频");
        }

        var dir = Path.IsPathRooted(options.Value.Upload.Dir)
            ? options.Value.Upload.Dir
            : Path.Combine(AppContext.BaseDirectory, options.Value.Upload.Dir);
        Directory.CreateDirectory(dir);
        var fileName = $"notice_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{Random.Shared.Next(10000):D4}{extension}";
        await using (var stream = File.Create(Path.Combine(dir, fileName)))
        {
            await file.CopyToAsync(stream);
        }
        return new NoticeMediaDto("video", options.Value.Upload.UrlPrefix.TrimEnd('/') + "/" + fileName);
    }

    private async Task<Dictionary<string, string>> ReadHashAsync(
        string key, Dictionary<string, string> defaults)
    {
        try
        {
            var entries = await redis.GetDatabase().HashGetAllAsync(key);
            if (entries.Length == 0) return new Dictionary<string, string>(defaults);

            var stored = entries.ToDictionary(x => x.Name.ToString(), x => x.Value.ToString());
            var result = new Dictionary<string, string>();
            foreach (var item in defaults)
            {
                result[item.Key] = stored.TryGetValue(item.Key, out var value) && value.Length > 0
                    ? value
                    : item.Value;
            }
            return result;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 站点配置读取失败: {Key}", key);
            return new Dictionary<string, string>(defaults);
        }
    }

    private async Task WriteHashAsync(string key, Dictionary<string, string> values)
    {
        try
        {
            var entries = values.Select(x => new HashEntry(x.Key, x.Value)).ToArray();
            var db = redis.GetDatabase();
            await db.HashSetAsync(key, entries);
            await db.KeyExpireAsync(key, Ttl);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis 站点配置写入失败: {Key}", key);
        }
    }
}
