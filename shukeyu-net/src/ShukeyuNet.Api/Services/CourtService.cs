using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class CourtService(AppDbContext db)
{
    public async Task<List<CourtDto>> ListAsync() =>
        await db.Courts.Where(x => x.Enabled && !x.DeleteFlag)
            .OrderBy(x => x.Sort).ThenBy(x => x.Id)
            .Select(x => new CourtDto(x.Id, x.Name, x.Address, x.Lat, x.Lng, x.Sort,
                x.Enabled ? 1 : 0, x.CreateTime, x.UpdateTime))
            .ToListAsync();

    public async Task<List<CourtAdminDto>> AdminListAsync()
    {
        var courts = await db.Courts.Where(x => !x.DeleteFlag)
            .OrderBy(x => x.Sort).ThenBy(x => x.Id).ToListAsync();
        if (courts.Count == 0) return [];

        var ids = courts.Select(x => x.Id).ToList();
        var gameCounts = await db.Games.Where(x => x.CourtId.HasValue && ids.Contains(x.CourtId.Value))
            .GroupBy(x => x.CourtId!.Value)
            .Select(x => new { Id = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);
        var tournamentCounts = await db.Tournaments.Where(x => x.CourtId.HasValue && ids.Contains(x.CourtId.Value))
            .GroupBy(x => x.CourtId!.Value)
            .Select(x => new { Id = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);

        return courts.Select(x => new CourtAdminDto(
            x.Id, x.Name, x.Address, x.Lat, x.Lng, x.Sort, x.Enabled ? 1 : 0,
            x.CreateTime, x.UpdateTime,
            gameCounts.GetValueOrDefault(x.Id), tournamentCounts.GetValueOrDefault(x.Id))).ToList();
    }

    public async Task<CourtDto> CreateAsync(CourtPayload payload)
    {
        await EnsureNameAvailableAsync(null, payload.Name);
        var now = DateTime.Now;
        var court = new Court
        {
            Name = payload.Name.Trim(),
            Address = NullIfBlank(payload.Address),
            Lat = payload.Lat,
            Lng = payload.Lng,
            Sort = payload.Sort,
            Enabled = payload.Enabled != 0,
            CreateTime = now,
            UpdateTime = now,
        };
        db.Courts.Add(court);
        await db.SaveChangesAsync();
        return ToDto(court);
    }

    public async Task<CourtDto> UpdateAsync(long id, CourtPayload payload)
    {
        var court = await FindAsync(id);
        await EnsureNameAvailableAsync(id, payload.Name);
        court.Name = payload.Name.Trim();
        court.Address = NullIfBlank(payload.Address);
        court.Lat = payload.Lat;
        court.Lng = payload.Lng;
        court.Sort = payload.Sort;
        court.Enabled = payload.Enabled != 0;
        court.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToDto(court);
    }

    public async Task DeleteAsync(long id)
    {
        var court = await FindAsync(id);
        var games = await db.Games.CountAsync(x => x.CourtId == id);
        var tournaments = await db.Tournaments.CountAsync(x => x.CourtId == id);
        if (games > 0 || tournaments > 0)
        {
            throw new BizException(ErrorCodes.ParamError,
                $"该球场仍被 {games} 个球局、{tournaments} 个赛事使用；请改为「停用」");
        }
        court.DeleteFlag = true;
        court.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task<CourtDto> ToggleAsync(long id)
    {
        var court = await FindAsync(id);
        court.Enabled = !court.Enabled;
        court.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToDto(court);
    }

    private async Task<Court> FindAsync(long id) =>
        await db.Courts.FirstOrDefaultAsync(x => x.Id == id && !x.DeleteFlag)
        ?? throw new BizException(ErrorCodes.ParamError, "球场不存在");

    private async Task EnsureNameAvailableAsync(long? excludeId, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new BizException(ErrorCodes.ParamError, "球场名称不能为空");
        var exists = await db.Courts.AnyAsync(x => x.Name == name.Trim() && !x.DeleteFlag &&
            (!excludeId.HasValue || x.Id != excludeId.Value));
        if (exists) throw new BizException(ErrorCodes.ParamError, "球场名称已存在：" + name);
    }

    private static CourtDto ToDto(Court x) => new(
        x.Id, x.Name, x.Address, x.Lat, x.Lng, x.Sort, x.Enabled ? 1 : 0, x.CreateTime, x.UpdateTime);

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
