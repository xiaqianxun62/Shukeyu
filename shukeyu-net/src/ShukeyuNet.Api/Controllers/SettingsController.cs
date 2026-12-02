using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("settings")]
public sealed class SettingsController(
    SettingsService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("home-poem")]
    public async Task<ApiResponse<Dictionary<string, string>>> GetHomePoem() =>
        ApiResponse<Dictionary<string, string>>.Ok(await service.GetHomePoemAsync());

    [Authorize]
    [HttpPut("home-poem")]
    public async Task<ApiResponse<Dictionary<string, string>>> UpdateHomePoem([FromBody] Dictionary<string, string>? patch)
    {
        await RequireManageAsync();
        return ApiResponse<Dictionary<string, string>>.Ok(await service.UpdateHomePoemAsync(patch));
    }

    [AllowAnonymous]
    [HttpGet("home-notice")]
    public async Task<ApiResponse<Dictionary<string, string>>> GetHomeNotice() =>
        ApiResponse<Dictionary<string, string>>.Ok(await service.GetHomeNoticeAsync());

    [Authorize]
    [HttpPut("home-notice")]
    public async Task<ApiResponse<Dictionary<string, string>>> UpdateHomeNotice([FromBody] Dictionary<string, string>? patch)
    {
        await RequireManageAsync();
        return ApiResponse<Dictionary<string, string>>.Ok(await service.UpdateHomeNoticeAsync(patch));
    }

    [AllowAnonymous]
    [HttpGet("footer")]
    public async Task<ApiResponse<Dictionary<string, string>>> GetFooter() =>
        ApiResponse<Dictionary<string, string>>.Ok(await service.GetFooterAsync());

    [Authorize]
    [HttpPut("footer")]
    public async Task<ApiResponse<Dictionary<string, string>>> UpdateFooter([FromBody] Dictionary<string, string>? patch)
    {
        await RequireManageAsync();
        return ApiResponse<Dictionary<string, string>>.Ok(await service.UpdateFooterAsync(patch));
    }

    [AllowAnonymous]
    [HttpGet("club-culture")]
    public async Task<ApiResponse<Dictionary<string, string>>> GetClubCulture() =>
        ApiResponse<Dictionary<string, string>>.Ok(await service.GetClubCultureAsync());

    [Authorize]
    [HttpPut("club-culture")]
    public async Task<ApiResponse<Dictionary<string, string>>> UpdateClubCulture([FromBody] Dictionary<string, string>? patch)
    {
        await RequireManageAsync();
        return ApiResponse<Dictionary<string, string>>.Ok(await service.UpdateClubCultureAsync(patch));
    }

    [AllowAnonymous]
    [HttpGet("culture-timeline")]
    public async Task<ApiResponse<CultureTimelineSettingsDto>> GetCultureTimeline() =>
        ApiResponse<CultureTimelineSettingsDto>.Ok(new CultureTimelineSettingsDto(await service.GetCultureTimelineItemsAsync()));

    [Authorize]
    [HttpPut("culture-timeline")]
    public async Task<ApiResponse<CultureTimelineSettingsDto>> UpdateCultureTimeline([FromBody] CultureTimelineSettingsDto body)
    {
        await RequireManageAsync();
        return ApiResponse<CultureTimelineSettingsDto>.Ok(
            new CultureTimelineSettingsDto(await service.UpdateCultureTimelineItemsAsync(body.Items)));
    }

    [Authorize]
    [HttpPost("upload-notice-media")]
    public async Task<ApiResponse<NoticeMediaDto>> UploadNoticeMedia([FromForm] IFormFile file)
    {
        await RequireManageAsync();
        return ApiResponse<NoticeMediaDto>.Ok(await service.UploadNoticeMediaAsync(file));
    }

    private async Task RequireManageAsync() =>
        await permissions.RequireAsync(current.Require(), PermissionService.ManageSettings);
}
