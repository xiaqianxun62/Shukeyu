using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("visit-logs")]
public sealed class VisitLogController(VisitLogService service, PermissionService permissions, CurrentUser current)
    : ControllerBase
{
    [Authorize]
    [HttpGet]
    public async Task<ApiResponse<List<VisitLogDto>>> List([FromQuery] string? ip = null, [FromQuery] int limit = 100)
    {
        await permissions.RequireAsync(current.Require(), PermissionService.ViewLogs);
        return ApiResponse<List<VisitLogDto>>.Ok(await service.ListAsync(ip, limit));
    }
}
