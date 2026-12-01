using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("auth")]
public sealed class AuthController(AuthService service, CaptchaService captcha, CurrentUser current) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("captcha")]
    public async Task<ApiResponse<CaptchaResult>> Captcha() =>
        ApiResponse<CaptchaResult>.Ok(await captcha.IssueAsync());

    [AllowAnonymous]
    [HttpGet("name-check")]
    public async Task<ApiResponse<NameCheckResult>> NameCheck([FromQuery] string name, [FromQuery] long? excludeId = null) =>
        ApiResponse<NameCheckResult>.Ok(new NameCheckResult(await service.NameAvailableAsync(name, excludeId)));

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ApiResponse<AuthResult>> Register([FromBody] RegisterRequest request) =>
        ApiResponse<AuthResult>.Ok(await service.RegisterAsync(request));

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ApiResponse<AuthResult>> Login([FromBody] LoginRequest request) =>
        ApiResponse<AuthResult>.Ok(await service.LoginAsync(request));

    [AllowAnonymous]
    [HttpPost("wxlogin")]
    public async Task<ApiResponse<AuthResult>> WxLogin([FromBody] WxLoginRequest request) =>
        ApiResponse<AuthResult>.Ok(await service.WxLoginAsync(request));

    [Authorize]
    [HttpGet("me")]
    public async Task<ApiResponse<AuthResult>> Me() =>
        ApiResponse<AuthResult>.Ok(await service.MeAsync(current.Require()));

    [Authorize]
    [HttpPost("profile")]
    public async Task<ApiResponse<AuthResult>> UpdateProfilePost([FromBody] ProfileUpdateRequest request) =>
        ApiResponse<AuthResult>.Ok(await service.UpdateProfileAsync(current.Require(), request));

    [Authorize]
    [HttpPut("profile")]
    public async Task<ApiResponse<AuthResult>> UpdateProfile([FromBody] ProfileUpdateRequest request) =>
        ApiResponse<AuthResult>.Ok(await service.UpdateProfileAsync(current.Require(), request));

    [Authorize]
    [HttpPut("password")]
    public async Task<ApiResponse<AuthResult>> ChangePassword([FromBody] ChangePasswordRequest request) =>
        ApiResponse<AuthResult>.Ok(await service.ChangePasswordAsync(current.Require(), request));

    [Authorize]
    [HttpPost("avatar")]
    public async Task<ApiResponse<AvatarResult>> UploadAvatar([FromForm] IFormFile file) =>
        ApiResponse<AvatarResult>.Ok(new AvatarResult(await service.UploadAvatarAsync(current.Require(), file)));

    [Authorize]
    [HttpPost("logout")]
    public ApiResponse<object?> Logout()
    {
        service.Logout(Request.Headers.Authorization.ToString());
        return ApiResponse.Ok();
    }
}
