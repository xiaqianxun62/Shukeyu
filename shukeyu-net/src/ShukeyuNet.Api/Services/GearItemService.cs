using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class GearItemService(AppDbContext db)
{
    public async Task<List<GearItemDto>> ListAsync(string? keyword, string? category, bool includeDisabled)
    {
        var query = db.GearItems.AsQueryable();
        if (!includeDisabled) query = query.Where(x => x.Enabled);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category.Trim());
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = $"%{keyword.Trim()}%";
            query = query.Where(x =>
                EF.Functions.Like(x.Name, kw) ||
                EF.Functions.Like(x.Brand ?? "", kw) ||
                EF.Functions.Like(x.Model ?? "", kw) ||
                EF.Functions.Like(x.Category, kw));
        }
        var rows = await query.OrderBy(x => x.Category).ThenBy(x => x.Sort).ThenBy(x => x.Id).ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<GearItemDto> GetAsync(long id)
    {
        var row = await db.GearItems.FirstOrDefaultAsync(x => x.Id == id)
                  ?? throw new BizException(ErrorCodes.NotFound, "装备条目不存在");
        return ToDto(row);
    }

    public async Task<GearItemDto> CreateAsync(GearPayload payload)
    {
        var row = new GearItem();
        Apply(row, payload);
        row.CreateTime = DateTime.Now;
        row.UpdateTime = DateTime.Now;
        db.GearItems.Add(row);
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task<GearItemDto> UpdateAsync(long id, GearPayload payload)
    {
        var row = await db.GearItems.FirstOrDefaultAsync(x => x.Id == id)
                  ?? throw new BizException(ErrorCodes.NotFound, "装备条目不存在");
        Apply(row, payload);
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task DeleteAsync(long id)
    {
        var row = await db.GearItems.FirstOrDefaultAsync(x => x.Id == id)
                  ?? throw new BizException(ErrorCodes.NotFound, "装备条目不存在");
        row.Deleted = true;
        await db.SaveChangesAsync();
    }

    private static void Apply(GearItem row, GearPayload payload)
    {
        row.Category = payload.Category.Trim();
        row.Name = payload.Name.Trim();
        row.Brand = NullIfBlank(payload.Brand);
        row.Model = NullIfBlank(payload.Model);
        row.Description = NullIfBlank(payload.Description);
        row.Price = NullIfBlank(payload.Price);
        row.Link = NullIfBlank(payload.Link);
        row.Photos = NullIfBlank(payload.Photos);
        row.Sort = payload.Sort;
        row.TileSize = payload.TileSize is "2x1" or "2x2" ? payload.TileSize : "1x1";
        row.Enabled = payload.Enabled;
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static GearItemDto ToDto(GearItem x) => new(
        x.Id, x.Category, x.Name, x.Brand, x.Model, x.Description, x.Price, x.Link,
        x.Photos, x.Sort, x.TileSize, x.Enabled);
}
