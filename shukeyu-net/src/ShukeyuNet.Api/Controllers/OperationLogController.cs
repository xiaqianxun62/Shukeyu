using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("operation-logs")]
public sealed class OperationLogController(OperationLogService service, PermissionService permissions, CurrentUser current) : ControllerBase
{
    [Authorize]
    [HttpGet]
    public async Task<ApiResponse<List<OperationLogQueryDto>>> Page(
        [FromQuery] long? userId = null,
        [FromQuery] string? module = null,
        [FromQuery] bool? success = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        await permissions.RequireAsync(current.Require(), PermissionService.ViewLogs);
        return ApiResponse<List<OperationLogQueryDto>>.Ok(
            await service.PageAsync(userId, module, success, from, to, page, pageSize));
    }
}
