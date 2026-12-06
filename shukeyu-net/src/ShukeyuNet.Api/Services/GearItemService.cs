using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class GearItemService(AppDbContext db)
{
    private const int MaxImportItems = 1000;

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

    public async Task<GearImportResultDto> ImportAsync(List<GearImportItemDto> items, bool overwrite, long operatorId)
    {
        if (items is null || items.Count == 0) throw new BizException(ErrorCodes.ParamError, "导入数据为空");
        if (items.Count > MaxImportItems)
            throw new BizException(ErrorCodes.ParamError, $"单次最多导入 {MaxImportItems} 条，请拆分后重试");

        var existingRows = await db.GearItems.ToListAsync();
        var bySku = new Dictionary<string, GearItem>(StringComparer.OrdinalIgnoreCase);
        var byName = new Dictionary<string, GearItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in existingRows)
        {
            if (!string.IsNullOrWhiteSpace(row.SkuCode)) bySku.TryAdd(SkuKey(row.SkuCode), row);
            if (!string.IsNullOrWhiteSpace(row.Name)) byName.TryAdd(NameKey(row.Brand, row.Name), row);
        }

        var failures = new List<GearImportFailureDto>();
        var created = 0;
        var updated = 0;
        var skipped = 0;
        var now = DateTime.Now;

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var reason = Validate(item);
            if (reason is not null)
            {
                if (failures.Count < 20) failures.Add(new GearImportFailureDto(i + 1, item?.Name, reason));
                continue;
            }

            var existing = FindExisting(item!, bySku, byName);
            if (existing is not null && !overwrite)
            {
                skipped++;
                continue;
            }

            if (existing is null)
            {
                var row = new GearItem
                {
                    CreateTime = now,
                    UpdateTime = now,
                    Sort = 0,
                    TileSize = "1x1",
                    Enabled = true,
                };
                ApplyImport(row, item!);
                db.GearItems.Add(row);
                bySku.TryAdd(SkuKey(item!.SkuCode!), row);
                byName.TryAdd(NameKey(item.Brand, item.Name), row);
                created++;
            }
            else
            {
                ApplyImport(existing, item!);
                existing.UpdateTime = now;
                updated++;
            }
        }

        await db.SaveChangesAsync();
        _ = operatorId;
        return new GearImportResultDto(items.Count, created, updated, skipped, failures.Count, failures);
    }

    private static void Apply(GearItem row, GearPayload payload)
    {
        row.Category = payload.Category.Trim();
        row.Name = payload.Name.Trim();
        row.Brand = NullIfBlank(payload.Brand);
        row.Model = NullIfBlank(payload.Model);
        row.SkuCode = NullIfBlank(payload.SkuCode);
        row.Series = NullIfBlank(payload.Series);
        row.OriginPlace = NullIfBlank(payload.OriginPlace);
        row.Description = NullIfBlank(payload.Description);
        row.Price = NullIfBlank(payload.Price);
        row.Link = NullIfBlank(payload.Link);
        row.Photos = NullIfBlank(payload.Photos);
        row.Sort = payload.Sort;
        row.TileSize = payload.TileSize is "2x1" or "2x2" ? payload.TileSize : "1x1";
        row.Enabled = payload.Enabled;
    }

    private static void ApplyImport(GearItem row, GearImportItemDto item)
    {
        row.Category = item.Category!.Trim();
        row.Name = item.Name!.Trim();
        row.Brand = NullIfBlank(item.Brand);
        row.Model = NullIfBlank(item.Model);
        row.SkuCode = NullIfBlank(item.SkuCode);
        row.Series = NullIfBlank(item.Series);
        row.OriginPlace = NullIfBlank(item.OriginPlace);
        row.Description = NullIfBlank(item.Description);
        row.Price = NullIfBlank(item.Price);
        row.Link = NullIfBlank(item.Link);
        row.Photos = MergePhotos(row.Photos, item.PhotoUrl);
    }

    private static GearItem? FindExisting(GearImportItemDto item,
        Dictionary<string, GearItem> bySku, Dictionary<string, GearItem> byName)
    {
        if (!string.IsNullOrWhiteSpace(item.SkuCode) &&
            bySku.TryGetValue(SkuKey(item.SkuCode), out var bySkuHit))
        {
            return bySkuHit;
        }
        if (!byName.TryGetValue(NameKey(item.Brand, item.Name), out var byNameHit)) return null;
        if (!string.IsNullOrWhiteSpace(item.SkuCode) && !string.IsNullOrWhiteSpace(byNameHit.SkuCode)) return null;
        return byNameHit;
    }

    private static string SkuKey(string value) => value.Trim().ToUpperInvariant();

    private static string NameKey(string? brand, string? name) =>
        $"{(brand ?? "").Trim().ToLowerInvariant()}|{(name ?? "").Trim().ToLowerInvariant()}";

    private static string? MergePhotos(string? existing, string? incoming)
    {
        if (string.IsNullOrWhiteSpace(incoming)) return NullIfBlank(existing);
        var lines = (existing ?? "")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        var incomingLines = incoming
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        // 旧的川崎数据把 PDF 目录当成图片URL，重新导入时把真实图片提到最前，避免封面仍是 PDF。
        var hasRealImage = incomingLines.Exists(IsImageUrl);
        var firstIsNotImage = lines.Count == 0 || !IsImageUrl(lines[0]);
        if (hasRealImage && firstIsNotImage)
        {
            var additions = incomingLines.Where(x => !lines.Contains(x, StringComparer.Ordinal)).ToList();
            lines.InsertRange(0, additions);
            return string.Join('\n', lines);
        }

        foreach (var raw in incomingLines)
        {
            if (!lines.Contains(raw, StringComparer.Ordinal)) lines.Add(raw);
        }
        return lines.Count == 0 ? null : string.Join('\n', lines);
    }

    private static bool IsImageUrl(string value) =>
        System.Text.RegularExpressions.Regex.IsMatch(
            value, @"\.(png|jpe?g|webp|gif)(\?|$)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static string? Validate(GearImportItemDto? item)
    {
        if (item is null) return "条目为空";
        if (string.IsNullOrWhiteSpace(item.Category)) return "分类不能为空";
        if (string.IsNullOrWhiteSpace(item.Name)) return "装备名称不能为空";
        return null;
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static GearItemDto ToDto(GearItem x) => new(
        x.Id, x.Category, x.Name, x.Brand, x.Model, x.SkuCode, x.Series, x.OriginPlace,
        x.Description, x.Price, x.Link, x.Photos, x.Sort, x.TileSize, x.Enabled);
}
