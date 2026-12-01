using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("ranking")]
public sealed class RankingController(RankingService service) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<List<RankingItemDto>>> Top([FromQuery] int n = 10, [FromQuery] int type = 1) =>
        ApiResponse<List<RankingItemDto>>.Ok(await service.TopAsync(n, Math.Clamp(type, 1, 3)));

    [AllowAnonymous]
    [HttpGet("rebuild")]
    public async Task<ApiResponse<string>> Rebuild() =>
        ApiResponse<string>.Ok(await service.RebuildAsync());
}
