using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Common;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public ApiResponse<object?> Get() => ApiResponse.Ok(new { status = "ok", service = "shukeyu-net" });
}
