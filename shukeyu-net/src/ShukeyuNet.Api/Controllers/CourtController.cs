using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("courts")]
public sealed class CourtController(
    CourtService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<List<CourtDto>>> List() =>
        ApiResponse<List<CourtDto>>.Ok(await service.ListAsync());

    [Authorize]
    [HttpGet("admin")]
    public async Task<ApiResponse<List<CourtAdminDto>>> AdminList()
    {
        await RequireManageAsync();
        return ApiResponse<List<CourtAdminDto>>.Ok(await service.AdminListAsync());
    }

    [Authorize]
    [HttpPost]
    public async Task<ApiResponse<CourtDto>> Create([FromBody] CourtPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<CourtDto>.Ok(await service.CreateAsync(payload));
    }

    [Authorize]
    [HttpPut("{id:long}")]
    public async Task<ApiResponse<CourtDto>> Update(long id, [FromBody] CourtPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<CourtDto>.Ok(await service.UpdateAsync(id, payload));
    }

    [Authorize]
    [HttpDelete("{id:long}")]
    public async Task<ApiResponse<object?>> Delete(long id)
    {
        await RequireManageAsync();
        await service.DeleteAsync(id);
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpPut("{id:long}/toggle")]
    public async Task<ApiResponse<CourtDto>> Toggle(long id)
    {
        await RequireManageAsync();
        return ApiResponse<CourtDto>.Ok(await service.ToggleAsync(id));
    }

    private async Task RequireManageAsync() =>
        await permissions.RequireAsync(current.Require(), PermissionService.ManageCourt);
}
