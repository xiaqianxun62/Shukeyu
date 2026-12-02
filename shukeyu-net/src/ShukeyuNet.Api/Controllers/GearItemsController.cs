using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("gear-items")]
public sealed class GearItemsController(GearItemService service, PermissionService permissions, CurrentUser current) : ControllerBase
{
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

    private async Task RequireManageAsync() =>
        await permissions.RequireAsync(current.Require(), PermissionService.ManageSettings);
}
