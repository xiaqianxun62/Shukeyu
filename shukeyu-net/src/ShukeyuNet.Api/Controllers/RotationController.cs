using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("rotation")]
public sealed class RotationController(
    RotationService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("plan")]
    public ApiResponse<object> Plan([FromBody] RotationPlanRequest request) =>
        ApiResponse<object>.Ok(service.PlanAsync(request).Result);

    [Authorize]
    [HttpPost("game/{gameId:long}")]
    public async Task<ApiResponse<object>> PlanForGame(long gameId, [FromBody] RotationPlanRequest request) =>
        ApiResponse<object>.Ok(await service.SaveForGameAsync(gameId, current.Require(), request, await IsAdminAsync()));

    [Authorize]
    [HttpGet("game/{gameId:long}")]
    public async Task<ApiResponse<object?>> GetForGame(long gameId) =>
        ApiResponse<object?>.Ok(await service.GetForGameAsync(gameId));

    private async Task<bool> IsAdminAsync()
    {
        var userId = current.UserId;
        if (!userId.HasValue) return false;
        var codes = await permissions.GetCodesAsync(userId.Value);
        return codes.Contains(PermissionService.ManageGames);
    }
}
