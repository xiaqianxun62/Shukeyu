using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("stats")]
public sealed class StatsController(StatsService service) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("overview")]
    public async Task<ApiResponse<StatsOverviewDto>> Overview() =>
        ApiResponse<StatsOverviewDto>.Ok(await service.OverviewAsync());
}
