using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("tournaments")]
public sealed class TournamentController(
    TournamentService service,
    PermissionService permissions,
    CurrentUser current,
    AppDbContext db) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<object>> List() =>
        ApiResponse<object>.Ok(await service.ListAsync(current.UserId));

    [AllowAnonymous]
    [HttpGet("{id:long}")]
    public async Task<ApiResponse<object>> Get(long id) =>
        ApiResponse<object>.Ok(await service.DetailAsync(id, current.UserId, await IsAdminAsync()));

    [AllowAnonymous]
    [HttpGet("{id:long}/bracket")]
    public async Task<ApiResponse<object>> Bracket(long id) =>
        ApiResponse<object>.Ok(await service.BracketAsync(id, current.UserId));

    [AllowAnonymous]
    [HttpGet("{id:long}/matches")]
    public async Task<ApiResponse<object>> Matches(long id) =>
        ApiResponse<object>.Ok(await service.MatchesAsync(id, current.UserId, await IsAdminAsync()));

    [Authorize]
    [HttpGet("manage")]
    public async Task<ApiResponse<object>> ManageList([FromQuery] int? status = null, [FromQuery] string? keyword = null)
    {
        await permissions.RequireAsync(current.Require(), PermissionService.ManageTournament);
        return ApiResponse<object>.Ok(await service.ManageListAsync(status, keyword));
    }

    [Authorize]
    [HttpGet("{id:long}/entries")]
    public async Task<ApiResponse<object>> Entries(long id)
    {
        await RequireOwnerOrAdminAsync(id);
        return ApiResponse<object>.Ok(await service.EntriesAsync(id));
    }

    [Authorize]
    [HttpPost]
    public async Task<ApiResponse<object>> Create([FromBody] TournamentForm form)
    {
        await permissions.RequireAsync(current.Require(), PermissionService.ManageTournament);
        return ApiResponse<object>.Ok(await service.CreateAsync(current.Require(), form));
    }

    [Authorize]
    [HttpPost("simulate")]
    public ApiResponse<object> Simulate([FromBody] TournamentSimulateRequest request) =>
        ApiResponse<object>.Ok(service.SimulateAsync(request).Result);

    [Authorize]
    [HttpPut("{id:long}")]
    public async Task<ApiResponse<object>> Update(long id, [FromBody] TournamentForm form)
    {
        await RequireOwnerOrAdminAsync(id);
        return ApiResponse<object>.Ok(await service.UpdateAsync(id, form));
    }

    [Authorize]
    [HttpPost("{id:long}/draw")]
    public async Task<ApiResponse<object>> Draw(long id)
    {
        await RequireOwnerOrAdminAsync(id);
        return ApiResponse<object>.Ok(await service.DrawAsync(id));
    }

    [Authorize]
    [HttpPut("{id:long}/cancel")]
    public async Task<ApiResponse<object?>> Cancel(long id)
    {
        await RequireOwnerOrAdminAsync(id);
        await service.CancelAsync(id);
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpGet("partners/lookup")]
    public async Task<ApiResponse<object>> LookupPartner([FromQuery] string account) =>
        ApiResponse<object>.Ok(await service.LookupPartnerAsync(account));

    [Authorize]
    [HttpPost("{id:long}/entries")]
    public async Task<ApiResponse<object>> Entry(long id, [FromBody] TournamentEntryRequest request) =>
        ApiResponse<object>.Ok(await service.EntryAsync(id, current.Require(), request));

    [Authorize]
    [HttpDelete("{id:long}/entries/{entryId:long}")]
    public async Task<ApiResponse<object?>> RemoveEntry(long id, long entryId)
    {
        await service.RemoveEntryAsync(id, entryId, await IsAdminAsync());
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpPut("matches/{matchId:long}/score")]
    public async Task<ApiResponse<object>> Score(long matchId, [FromBody] TournamentScoreRequest request) =>
        ApiResponse<object>.Ok(await service.ScoreAsync(matchId, request, current.Require()));

    private async Task<bool> IsAdminAsync()
    {
        var userId = current.UserId;
        if (!userId.HasValue) return false;
        var codes = await permissions.GetCodesAsync(userId.Value);
        return codes.Contains(PermissionService.ManageTournament);
    }

    private async Task RequireOwnerOrAdminAsync(long id)
    {
        var userId = current.Require();
        if (await IsAdminAsync()) return;
        var creatorId = await db.Tournaments.Where(x => x.Id == id).Select(x => x.CreatorId).FirstOrDefaultAsync();
        if (creatorId != userId) throw new BizException(ErrorCodes.Forbidden, "仅创建人或管理员可操作");
    }
}
