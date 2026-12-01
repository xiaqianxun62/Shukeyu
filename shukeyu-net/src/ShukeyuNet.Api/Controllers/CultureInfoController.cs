using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("culture-info")]
public sealed class CultureInfoController(
    CultureInfoService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<Dictionary<string, string>>> Get() =>
        ApiResponse<Dictionary<string, string>>.Ok(await service.GetAsync());

    [Authorize]
    [HttpPut]
    public async Task<ApiResponse<Dictionary<string, string>>> Update([FromBody] Dictionary<string, string> patch)
    {
        await permissions.RequireAsync(current.Require(), PermissionService.ManageSettings);
        return ApiResponse<Dictionary<string, string>>.Ok(await service.UpdateAsync(patch));
    }
}
