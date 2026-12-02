using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Configuration;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class UserGearService(AppDbContext db, IOptions<AppOptions> options)
{
    private readonly AppOptions _options = options.Value;

    public async Task<List<UserGearDto>> ListMineAsync(long userId)
    {
        var rows = await db.UserGearItems
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.Category).ThenBy(x => x.Sort).ThenBy(x => x.Id)
            .ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<PublicUserGearPageDto> ListPublicAsync(int page, int pageSize)
    {
        var current = Math.Max(1, page);
        var size = Math.Clamp(pageSize, 1, 24);
        var query = from gear in db.UserGearItems
                    join user in db.Users on gear.UserId equals user.Id
                    where !string.IsNullOrWhiteSpace(gear.Photos)
                    select new { gear, user };

        var total = await query.CountAsync();
        var rows = await query
            .OrderBy(x => x.gear.Sort)
            .ThenByDescending(x => x.gear.CreateTime)
            .ThenByDescending(x => x.gear.Id)
            .Skip((current - 1) * size)
            .Take(size)
            .ToListAsync();

        var pages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)size);
        var items = rows.Select(x => new PublicUserGearDto(
            x.gear.Id, x.gear.UserId, DisplayName(x.user), x.user.Avatar,
            x.gear.Category, x.gear.Name, x.gear.Brand, x.gear.Model,
            x.gear.Description, x.gear.Price, x.gear.Link, x.gear.Photos,
            x.gear.Source, x.gear.CreateTime)).ToList();
        return new PublicUserGearPageDto(items, current, size, total, pages);
    }

    public async Task<UserGearDto> CreateAsync(long userId, UserGearPayload payload)
    {
        var row = new UserGearItem
        {
            UserId = userId,
            CreateTime = DateTime.Now,
            UpdateTime = DateTime.Now,
        };
        Apply(row, payload);
        db.UserGearItems.Add(row);
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task<UserGearDto> UpdateAsync(long userId, long id, UserGearPayload payload)
    {
        var row = await RequireMineAsync(userId, id);
        Apply(row, payload);
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task DeleteAsync(long userId, long id)
    {
        var row = await RequireMineAsync(userId, id);
        row.Deleted = true;
        await db.SaveChangesAsync();
    }

    public async Task ReorderAsync(long userId, List<long> ids)
    {
        var rows = await db.UserGearItems.Where(x => x.UserId == userId && ids.Contains(x.Id)).ToListAsync();
        if (rows.Count != ids.Count)
        {
            throw new BizException(ErrorCodes.NotFound, "装备条目不存在");
        }
        for (var i = 0; i < ids.Count; i++)
        {
            var row = rows.First(x => x.Id == ids[i]);
            row.Sort = i;
        }
        await db.SaveChangesAsync();
    }

    public async Task<List<UserGearPhotoDto>> ListPhotosAsync(long userId)
    {
        var rows = await db.UserGearPhotos
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.Id)
            .ToListAsync();
        return rows.Select(x => new UserGearPhotoDto(x.Id, x.UserId, x.Url, x.CreateTime)).ToList();
    }

    public async Task<UserGearPhotoDto> AddPhotoAsync(long userId, string url)
    {
        var row = new UserGearPhoto { UserId = userId, Url = url, CreateTime = DateTime.Now };
        db.UserGearPhotos.Add(row);
        await db.SaveChangesAsync();
        return new UserGearPhotoDto(row.Id, row.UserId, row.Url, row.CreateTime);
    }

    public async Task DeletePhotoAsync(long userId, long id)
    {
        var row = await db.UserGearPhotos.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId)
                  ?? throw new BizException(ErrorCodes.NotFound, "图片不存在");
        row.Deleted = true;
        await db.SaveChangesAsync();
    }

    private async Task<UserGearItem> RequireMineAsync(long userId, long id)
    {
        var row = await db.UserGearItems.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId)
                  ?? throw new BizException(ErrorCodes.NotFound, "装备条目不存在");
        return row;
    }

    private static void Apply(UserGearItem row, UserGearPayload payload)
    {
        row.Category = payload.Category.Trim();
        row.Name = payload.Name.Trim();
        row.Brand = NullIfBlank(payload.Brand);
        row.Model = NullIfBlank(payload.Model);
        row.Description = NullIfBlank(payload.Description);
        row.Price = NullIfBlank(payload.Price);
        row.Link = NullIfBlank(payload.Link);
        row.Photos = NullIfBlank(payload.Photos);
        row.Source = payload.Source == "library" ? "library" : "custom";
        row.SourceGearId = row.Source == "library" ? payload.SourceGearId : null;
        row.Sort = payload.Sort;
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string DisplayName(UserEntity user)
    {
        if (user.NameDisplay == 0 && !string.IsNullOrWhiteSpace(user.Name)) return user.Name.Trim();
        if (!string.IsNullOrWhiteSpace(user.Nickname)) return user.Nickname.Trim();
        if (!string.IsNullOrWhiteSpace(user.Name)) return user.Name.Trim();
        return "球友" + user.Id;
    }

    private static UserGearDto ToDto(UserGearItem x) => new(
        x.Id, x.UserId, x.Category, x.Name, x.Brand, x.Model, x.Description, x.Price,
        x.Link, x.Photos, x.Source, x.SourceGearId, x.Sort);
}
