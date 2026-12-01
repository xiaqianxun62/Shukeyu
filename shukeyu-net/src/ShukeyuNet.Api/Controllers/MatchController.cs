using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("matches")]
public sealed class MatchController(MatchService service, CurrentUser current) : ControllerBase
{
    [Authorize]
    [HttpPost]
    public ApiResponse<object> Report([FromBody] MatchReportRequest request) =>
        ApiResponse<object>.Ok(service.ReportAsync(current.Require(), request).Result);

    [Authorize]
    [HttpPut("{id:long}/score")]
    public async Task<ApiResponse<object>> Score(long id, [FromBody] MatchScoreRequest request) =>
        ApiResponse<object>.Ok(await service.ScoreAsync(current.Require(), id, request));
}

[ApiController]
[Route("me")]
public sealed class MyHistoryController(MatchService service, CurrentUser current) : ControllerBase
{
    [Authorize]
    [HttpGet("matches")]
    public async Task<ApiResponse<object>> Matches() =>
        ApiResponse<object>.Ok(await service.MyMatchesAsync(current.Require()));

    [Authorize]
    [HttpGet("rating-history")]
    public async Task<ApiResponse<object>> RatingHistory() =>
        ApiResponse<object>.Ok(await service.MyRatingHistoryAsync(current.Require()));
}
