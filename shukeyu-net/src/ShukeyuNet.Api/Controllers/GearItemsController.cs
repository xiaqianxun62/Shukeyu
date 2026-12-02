using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("gear-items")]
public sealed class GearItemsController(GearItemService service, PermissionService permissions, CurrentUser current, AppDbContext db) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("page")]
    public async Task<ApiResponse<GearItemPageDto>> Page(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? keyword = null,
        [FromQuery] string? category = null)
    {
        var currentPage = Math.Max(1, page);
        var size = pageSize <= 0 ? 12 : Math.Min(pageSize, 60);

        var query = db.GearItems.Where(x => x.Enabled);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category!.Trim());
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword!.Trim();
            query = query.Where(x =>
                EF.Functions.Like(x.Name, $"%{kw}%") || EF.Functions.Like(x.Brand ?? "", $"%{kw}%") ||
                EF.Functions.Like(x.Model ?? "", $"%{kw}%") || EF.Functions.Like(x.Category, $"%{kw}%") ||
                EF.Functions.Like(x.SkuCode ?? "", $"%{kw}%") || EF.Functions.Like(x.Series ?? "", $"%{kw}%"));
        }

        var total = await query.CountAsync();
        var offset = (long)(currentPage - 1) * size;
        List<GearItem> rows = [];
        if (offset < total)
        {
            rows = await query.OrderBy(x => x.Category).ThenBy(x => x.Sort).ThenBy(x => x.Id)
                .Skip((int)offset).Take(size).ToListAsync();
        }

        var categories = await db.GearItems.Where(x => x.Enabled)
            .GroupBy(x => x.Category)
            .Select(g => new { g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Key)
            .Select(x => new GearCategoryCountDto(x.Key, x.Count)).ToListAsync();

        var pages = total == 0 ? 0 : (int)((total + size - 1) / size);
        var dto = new GearItemPageDto(rows.Select(ToDto).ToList(), categories, total,
            currentPage, size, pages, (long)currentPage * size < total);
        return ApiResponse<GearItemPageDto>.Ok(dto);
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<List<GearItemDto>>> List([FromQuery] string? keyword, [FromQuery] string? category) =>
        ApiResponse<List<GearItemDto>>.Ok(await service.ListAsync(keyword, category, includeDisabled: false));

    [Authorize]
    [HttpGet("manage")]
    public async Task<ApiResponse<List<GearItemDto>>> Manage()
    {
        await RequireManageAsync();
        return ApiResponse<List<GearItemDto>>.Ok(await service.ListAsync(null, null, includeDisabled: true));
    }

    [AllowAnonymous]
    [HttpGet("{id:long}")]
    public async Task<ApiResponse<GearItemDto>> Get(long id) =>
        ApiResponse<GearItemDto>.Ok(await service.GetAsync(id));

    [Authorize]
    [HttpPost("import")]
    public async Task<ApiResponse<GearImportResultDto>> Import(
        [FromBody] List<GearImportItemDto> items,
        [FromQuery] bool overwrite = true)
    {
        await RequireManageAsync();
        return ApiResponse<GearImportResultDto>.Ok(await service.ImportAsync(items, overwrite, current.Require()));
    }

    [Authorize]
    [HttpPost]
    public async Task<ApiResponse<GearItemDto>> Create([FromBody] GearPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<GearItemDto>.Ok(await service.CreateAsync(payload));
    }

    [Authorize]
    [HttpPut("{id:long}")]
    public async Task<ApiResponse<GearItemDto>> Update(long id, [FromBody] GearPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<GearItemDto>.Ok(await service.UpdateAsync(id, payload));
    }

    [Authorize]
    [HttpDelete("{id:long}")]
    public async Task<ApiResponse<object?>> Delete(long id)
    {
        await RequireManageAsync();
        await service.DeleteAsync(id);
        return ApiResponse.Ok();
    }

    private static GearItemDto ToDto(GearItem x) => new(
        x.Id, x.Category, x.Name, x.Brand, x.Model, x.SkuCode, x.Series, x.OriginPlace,
        x.Description, x.Price, x.Link, x.Photos, x.Sort, x.TileSize, x.Enabled);

    private async Task RequireManageAsync() =>
        await permissions.RequireAsync(current.Require(), PermissionService.ManageSettings);
}
