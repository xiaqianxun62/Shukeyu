using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("culture-timeline")]
public sealed class CultureTimelineController(
    CultureTimelineService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<List<CultureTimelineDto>>> List() =>
        ApiResponse<List<CultureTimelineDto>>.Ok(await service.ListAsync());

    [AllowAnonymous]
    [HttpGet("{id:long}")]
    public async Task<ApiResponse<CultureTimelineDto>> Get(long id) =>
        ApiResponse<CultureTimelineDto>.Ok(await service.GetAsync(id));

    [Authorize]
    [HttpPost]
    public async Task<ApiResponse<CultureTimelineDto>> Create([FromBody] CultureTimelinePayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<CultureTimelineDto>.Ok(await service.CreateAsync(payload, current.Require()));
    }

    [Authorize]
    [HttpPut("{id:long}")]
    public async Task<ApiResponse<CultureTimelineDto>> Update(long id, [FromBody] CultureTimelinePayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<CultureTimelineDto>.Ok(await service.UpdateAsync(id, payload, current.Require()));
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
