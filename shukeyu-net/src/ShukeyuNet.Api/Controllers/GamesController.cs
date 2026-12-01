using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("games")]
public sealed class GamesController(
    GameService service,
    PermissionService permissions,
    CurrentUser current,
    PhotoUploadService uploader) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ApiResponse<List<GameDto>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int size = 20,
        [FromQuery] string? keyword = null)
    {
        var includeVerified = await service.IsVerifiedUserAsync(current.UserId);
        return ApiResponse<List<GameDto>>.Ok(await service.ListAsync(page, size, keyword, includeVerified));
    }

    [AllowAnonymous]
    [HttpGet("title-check")]
    public async Task<ApiResponse<Dictionary<string, bool>>> TitleCheck(
        [FromQuery] string title,
        [FromQuery] long? excludeId = null) =>
        ApiResponse<Dictionary<string, bool>>.Ok(new Dictionary<string, bool>
        {
            ["available"] = await service.TitleAvailableAsync(title, excludeId),
        });

    [Authorize]
    [HttpGet("manage")]
    public async Task<ApiResponse<List<GameDto>>> ManageList()
    {
        await permissions.RequireAsync(current.Require(), PermissionService.ManageGames);
        return ApiResponse<List<GameDto>>.Ok(await service.ListForManageAsync());
    }

    [Authorize]
    [HttpGet("my")]
    public async Task<ApiResponse<List<GameDto>>> MyGames() =>
        ApiResponse<List<GameDto>>.Ok(await service.MyAsync(current.Require()));

    [Authorize]
    [HttpPost("upload-cover")]
    public async Task<ApiResponse<string>> UploadCover([FromForm] IFormFile file)
    {
        if (file is null || string.IsNullOrEmpty(file.ContentType) ||
            !file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            throw new BizException(ErrorCodes.ParamError, "仅支持图片格式");
        }
        return ApiResponse<string>.Ok(await uploader.UploadAsync(file, "cover"));
    }

    [AllowAnonymous]
    [HttpGet("{id:long}")]
    public async Task<ApiResponse<GameDto>> Get(long id) =>
        ApiResponse<GameDto>.Ok(await service.GetAsync(id, await IsAdminAsync()));

    [Authorize]
    [HttpPost]
    public async Task<ApiResponse<GameDto>> Create([FromBody] GameCreateRequest request) =>
        ApiResponse<GameDto>.Ok(await service.CreateAsync(current.Require(), request));

    [Authorize]
    [HttpPut("{id:long}")]
    public async Task<ApiResponse<GameDto>> Update(long id, [FromBody] GameCreateRequest request) =>
        ApiResponse<GameDto>.Ok(await service.UpdateAsync(id, current.Require(), request, await IsAdminAsync()));

    [Authorize]
    [HttpDelete("{id:long}")]
    public async Task<ApiResponse<object?>> Delete(long id)
    {
        await service.DeleteAsync(id, current.Require(), await IsAdminAsync());
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpPut("{id:long}/hide")]
    public async Task<ApiResponse<object?>> Hide(long id)
    {
        await service.SetHiddenAsync(id, current.Require(), true, await IsAdminAsync());
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpPut("{id:long}/unhide")]
    public async Task<ApiResponse<object?>> Unhide(long id)
    {
        await service.SetHiddenAsync(id, current.Require(), false, await IsAdminAsync());
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpPost("{id:long}/register")]
    public async Task<ApiResponse<GameDto>> Register(long id) =>
        ApiResponse<GameDto>.Ok(await service.RegisterAsync(id, current.Require()));

    [Authorize]
    [HttpDelete("{id:long}/register")]
    public async Task<ApiResponse<GameDto>> CancelRegistration(long id) =>
        ApiResponse<GameDto>.Ok(await service.CancelRegistrationAsync(id, current.Require()));

    [AllowAnonymous]
    [HttpGet("{id:long}/matches")]
    public async Task<ApiResponse<GameMatchesDto>> Matches(long id) =>
        ApiResponse<GameMatchesDto>.Ok(await service.MatchesAsync(id));

    [Authorize]
    [HttpPost("{id:long}/arrange")]
    public async Task<ApiResponse<ArrangeResponseDto>> Arrange(long id, [FromBody] ArrangeRequest? request) =>
        ApiResponse<ArrangeResponseDto>.Ok(await service.ArrangeAsync(id, request, current.Require(), await IsAdminAsync()));

    private async Task<bool> IsAdminAsync()
    {
        var userId = current.UserId;
        if (!userId.HasValue) return false;
        var codes = await permissions.GetCodesAsync(userId.Value);
        return codes.Contains(PermissionService.ManageGames);
    }
}
