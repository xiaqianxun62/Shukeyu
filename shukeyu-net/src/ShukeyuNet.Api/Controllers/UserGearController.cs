using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("user-gear")]
[Authorize]
public sealed class UserGearController(
    UserGearService service,
    PhotoUploadService uploader,
    CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("public")]
    public async Task<ApiResponse<PublicUserGearPageDto>> PublicList(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12) =>
        ApiResponse<PublicUserGearPageDto>.Ok(await service.ListPublicAsync(page, pageSize));

    [HttpGet]
    public async Task<ApiResponse<List<UserGearDto>>> List() =>
        ApiResponse<List<UserGearDto>>.Ok(await service.ListMineAsync(current.Require()));

    [HttpPost]
    public async Task<ApiResponse<UserGearDto>> Create([FromBody] UserGearPayload payload) =>
        ApiResponse<UserGearDto>.Ok(await service.CreateAsync(current.Require(), payload));

    [HttpPut("{id:long}")]
    public async Task<ApiResponse<UserGearDto>> Update(long id, [FromBody] UserGearPayload payload) =>
        ApiResponse<UserGearDto>.Ok(await service.UpdateAsync(current.Require(), id, payload));

    [HttpDelete("{id:long}")]
    public async Task<ApiResponse<object?>> Delete(long id)
    {
        await service.DeleteAsync(current.Require(), id);
        return ApiResponse.Ok();
    }

    [HttpPut("reorder")]
    public async Task<ApiResponse<object?>> Reorder([FromBody] ReorderRequest request)
    {
        await service.ReorderAsync(current.Require(), request.Ids);
        return ApiResponse.Ok();
    }

    [HttpGet("photos")]
    public async Task<ApiResponse<List<UserGearPhotoDto>>> ListPhotos() =>
        ApiResponse<List<UserGearPhotoDto>>.Ok(await service.ListPhotosAsync(current.Require()));

    [HttpPost("photos/upload")]
    public async Task<ApiResponse<UserGearPhotoDto>> UploadPhoto(IFormFile file, CancellationToken cancellationToken)
    {
        var url = await uploader.UploadAsync(file, "gear", cancellationToken);
        return ApiResponse<UserGearPhotoDto>.Ok(await service.AddPhotoAsync(current.Require(), url));
    }

    [HttpDelete("photos/{id:long}")]
    public async Task<ApiResponse<object?>> DeletePhoto(long id)
    {
        await service.DeletePhotoAsync(current.Require(), id);
        return ApiResponse.Ok();
    }
}
