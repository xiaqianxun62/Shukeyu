using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("fees")]
public sealed class FeeController(
    FeeService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [Authorize]
    [HttpGet("plans")]
    public async Task<ApiResponse<List<FeePlanDto>>> Plans()
    {
        await RequireManageAsync();
        return ApiResponse<List<FeePlanDto>>.Ok(await service.PlansAsync());
    }

    [Authorize]
    [HttpPost("plans")]
    public async Task<ApiResponse<FeePlanDto>> CreatePlan([FromBody] FeePlanPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<FeePlanDto>.Ok(await service.CreatePlanAsync(payload));
    }

    [Authorize]
    [HttpPut("plans/{id:long}")]
    public async Task<ApiResponse<FeePlanDto>> UpdatePlan(long id, [FromBody] FeePlanPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<FeePlanDto>.Ok(await service.UpdatePlanAsync(id, payload));
    }

    [Authorize]
    [HttpDelete("plans/{id:long}")]
    public async Task<ApiResponse<object?>> DeletePlan(long id)
    {
        await RequireManageAsync();
        await service.DeletePlanAsync(id);
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpPost("plans/{id:long}/bills")]
    public async Task<ApiResponse<BillRunDto>> GenerateBills(long id)
    {
        await RequireManageAsync();
        return ApiResponse<BillRunDto>.Ok(await service.GenerateBillsAsync(id));
    }

    [Authorize]
    [HttpGet("records")]
    public async Task<ApiResponse<List<FeeRecordDto>>> Records(
        [FromQuery] int? status = null,
        [FromQuery] string? category = null,
        [FromQuery] string? keyword = null)
    {
        var userId = current.Require();
        await RequireManageAsync(userId);
        return ApiResponse<List<FeeRecordDto>>.Ok(await service.RecordsAsync(userId, status, category, keyword));
    }

    [Authorize]
    [HttpGet("mine")]
    public async Task<ApiResponse<List<FeeRecordDto>>> Mine() =>
        ApiResponse<List<FeeRecordDto>>.Ok(await service.MineAsync(current.Require()));

    [Authorize]
    [HttpPut("records/{id:long}/pay")]
    public async Task<ApiResponse<FeeRecordDto>> Pay(
        long id, [FromQuery] string? method = null, [FromQuery] string? remark = null)
    {
        var userId = current.Require();
        await RequireManageAsync(userId);
        return ApiResponse<FeeRecordDto>.Ok(await service.PayAsync(userId, id, method, remark));
    }

    [Authorize]
    [HttpPut("records/{id:long}/unpay")]
    public async Task<ApiResponse<object?>> Unpay(long id)
    {
        await RequireManageAsync();
        await service.UnpayAsync(id);
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpDelete("records/{id:long}")]
    public async Task<ApiResponse<object?>> VoidRecord(long id)
    {
        await RequireManageAsync();
        await service.VoidRecordAsync(id);
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpPost("games/{gameId:long}/split")]
    public async Task<ApiResponse<BillRunDto>> SplitGame(long gameId, [FromBody] GameSplitPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<BillRunDto>.Ok(await service.SplitGameAsync(gameId, payload));
    }

    [Authorize]
    [HttpGet("summary")]
    public async Task<ApiResponse<FeeSummaryDto>> Summary()
    {
        await RequireManageAsync();
        return ApiResponse<FeeSummaryDto>.Ok(await service.SummaryAsync());
    }

    private async Task RequireManageAsync(long? userId = null) =>
        await permissions.RequireAsync(userId ?? current.Require(), PermissionService.ManageFees);
}
