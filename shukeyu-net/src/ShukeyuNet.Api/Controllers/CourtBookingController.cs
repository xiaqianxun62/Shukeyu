using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("court-bookings")]
[Authorize]
public sealed class CourtBookingController(CourtBookingService service, CurrentUser current) : ControllerBase
{
    [HttpGet("board")]
    public async Task<ApiResponse<CourtDayBoard>> Board([FromQuery] DateOnly? date) =>
        ApiResponse<CourtDayBoard>.Ok(await service.BoardAsync(current.Require(), date));

    [HttpPost]
    public async Task<ApiResponse<CourtBookingView>> Book([FromBody] CourtBookingRequest request) =>
        ApiResponse<CourtBookingView>.Ok(await service.BookAsync(current.Require(), request));

    [HttpDelete("{id:long}")]
    public async Task<ApiResponse<object?>> Cancel(long id)
    {
        await service.CancelAsync(current.Require(), id);
        return ApiResponse.Ok();
    }

    [HttpGet("mine")]
    public async Task<ApiResponse<List<CourtBookingView>>> Mine() =>
        ApiResponse<List<CourtBookingView>>.Ok(await service.MineAsync(current.Require()));

    [HttpGet("day")]
    public async Task<ApiResponse<List<CourtBookingView>>> Day([FromQuery] DateOnly? date, [FromQuery] long? courtId) =>
        ApiResponse<List<CourtBookingView>>.Ok(await service.DayAsync(current.Require(), date, courtId));
}
