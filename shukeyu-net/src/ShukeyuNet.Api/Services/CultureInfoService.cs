using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Data;

namespace ShukeyuNet.Api.Services;

/// <summary>俱乐部文化基础配置：单行落库，首次读取兼容旧 Redis 配置。</summary>
public sealed class CultureInfoService(AppDbContext db, SettingsService settings)
{
    public async Task<Dictionary<string, string>> GetAsync()
    {
        var row = await RowAsync();
        return ToMap(row);
    }

    public async Task<Dictionary<string, string>> UpdateAsync(Dictionary<string, string>? patch)
    {
        var row = await RowAsync();
        if (patch is not null)
        {
            if (patch.TryGetValue("enabled", out var enabled))
            {
                row.Enabled = enabled == "1" ? 1 : 0;
            }
            if (patch.TryGetValue("photos", out var photos))
            {
                row.Photos = (photos ?? "").Trim();
            }
            foreach (var key in new[] { "title", "slogan", "intro", "values" })
            {
                if (!patch.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value)) continue;
                var trimmed = value.Trim();
                switch (key)
                {
                    case "title": row.Title = trimmed; break;
                    case "slogan": row.Slogan = trimmed; break;
                    case "intro": row.Intro = trimmed; break;
                    case "values": row.CoreValues = trimmed; break;
                }
            }
        }
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToMap(row);
    }

    private async Task<CultureInfo> RowAsync()
    {
        var row = await db.CultureInfos.FirstOrDefaultAsync(x => x.Id == 1);
        if (row is not null) return row;

        Dictionary<string, string> legacy;
        try
        {
            legacy = await settings.GetClubCultureAsync();
        }
        catch
        {
            legacy = new Dictionary<string, string>();
        }

        row = new CultureInfo
        {
            Id = 1,
            Enabled = legacy.GetValueOrDefault("enabled") == "1" ? 1 : 0,
            Title = legacy.GetValueOrDefault("title", "数科羽俱乐部"),
            Slogan = legacy.GetValueOrDefault("slogan", ""),
            Intro = legacy.GetValueOrDefault("intro", ""),
            CoreValues = legacy.GetValueOrDefault("values", ""),
            Photos = legacy.GetValueOrDefault("photos", ""),
            CreateTime = DateTime.Now,
            UpdateTime = DateTime.Now,
        };
        db.CultureInfos.Add(row);
        await db.SaveChangesAsync();
        return row;
    }

    private static Dictionary<string, string> ToMap(CultureInfo row) => new()
    {
        ["enabled"] = row.Enabled == 1 ? "1" : "0",
        ["title"] = row.Title ?? "",
        ["slogan"] = row.Slogan ?? "",
        ["intro"] = row.Intro ?? "",
        ["values"] = row.CoreValues ?? "",
        ["photos"] = row.Photos ?? "",
    };
}
