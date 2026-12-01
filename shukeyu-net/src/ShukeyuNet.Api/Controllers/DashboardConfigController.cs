using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("dashboard-config")]
public sealed class DashboardConfigController(
    DashboardConfigService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<DashboardConfigDto>> Get() =>
        ApiResponse<DashboardConfigDto>.Ok(await service.GetAsync());

    [Authorize]
    [HttpPut]
    public async Task<ApiResponse<DashboardConfigDto>> Update([FromBody] DashboardConfigPatch patch)
    {
        await permissions.RequireAsync(current.Require(), PermissionService.ManageSettings);
        return ApiResponse<DashboardConfigDto>.Ok(await service.UpdateAsync(patch));
    }
}
