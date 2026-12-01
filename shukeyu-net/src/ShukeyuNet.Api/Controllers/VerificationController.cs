using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("verification")]
public sealed class VerificationController(
    VerificationService service,
    PermissionService permissions,
    CurrentUser current) : ControllerBase
{
    [Authorize]
    [HttpGet("questions")]
    public async Task<ApiResponse<List<VerificationQuestionDto>>> List()
    {
        await RequireManageAsync();
        return ApiResponse<List<VerificationQuestionDto>>.Ok(await service.ListAsync());
    }

    [Authorize]
    [HttpPost("questions")]
    public async Task<ApiResponse<VerificationQuestionDto>> Create([FromBody] VerificationQuestionPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<VerificationQuestionDto>.Ok(await service.CreateAsync(payload));
    }

    [Authorize]
    [HttpPut("questions/{id:long}")]
    public async Task<ApiResponse<VerificationQuestionDto>> Update(long id, [FromBody] VerificationQuestionPayload payload)
    {
        await RequireManageAsync();
        return ApiResponse<VerificationQuestionDto>.Ok(await service.UpdateAsync(id, payload));
    }

    [Authorize]
    [HttpDelete("questions/{id:long}")]
    public async Task<ApiResponse<object?>> Delete(long id)
    {
        await RequireManageAsync();
        await service.DeleteAsync(id);
        return ApiResponse.Ok();
    }

    [Authorize]
    [HttpGet("random")]
    public async Task<ApiResponse<PublicVerificationQuestionDto>> Random() =>
        ApiResponse<PublicVerificationQuestionDto>.Ok(await service.RandomAsync());

    [Authorize]
    [HttpPost("submit")]
    public async Task<ApiResponse<AnswerSubmitResult>> Submit([FromBody] AnswerSubmitRequest request) =>
        ApiResponse<AnswerSubmitResult>.Ok(await service.SubmitAsync(current.Require(), request));

    private async Task RequireManageAsync() =>
        await permissions.RequireAsync(current.Require(), PermissionService.ManageVerification);
}
