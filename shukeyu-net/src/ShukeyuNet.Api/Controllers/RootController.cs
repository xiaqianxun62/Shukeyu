using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Common;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
public sealed class RootController : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("/")]
    public ApiResponse<object> Index() => ApiResponse<object>.Ok(new
    {
        service = "shukeyu-net",
        version = "v1",
        description = "校园羽毛球球局系统 API",
        swaggerUi = "/api/swagger-ui.html",
        openApiJson = "/api/v3/api-docs",
        entries = new Dictionary<string, string>
        {
            ["登录"] = "POST /api/auth/login",
            ["注册"] = "POST /api/auth/register",
            ["当前用户"] = "GET /api/auth/me",
            ["球局列表"] = "GET /api/games",
            ["积分榜"] = "GET /api/ranking",
            ["赛事列表"] = "GET /api/tournaments",
        },
    });
}
