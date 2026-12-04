using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

/// <summary>接收 badminton-scout MCP 采集到的赛事线索；用 SHUKEYU_API_TOKEN 传 JWT。</summary>
[ApiController]
[Route("mcp")]
public sealed class McpController(McpService service) : ControllerBase
{
    [Authorize]
    [OperationLog("MCP", "赛事线索入库")]
    [HttpPost("matches")]
    public async Task<ApiResponse<McpMatchResultDto>> Save([FromBody] McpMatchRequest request) =>
        ApiResponse<McpMatchResultDto>.Ok(await service.SaveAsync(request));
}
