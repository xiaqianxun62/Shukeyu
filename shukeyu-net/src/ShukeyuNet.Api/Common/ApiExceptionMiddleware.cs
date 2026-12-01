using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace ShukeyuNet.Api.Common;

/// <summary>把业务异常统一转换为原有 {code,message,data} 响应，前端无需适配 ProblemDetails。</summary>
public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (BizException ex)
        {
            await WriteAsync(context, ex.Code, ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            await WriteAsync(context, ErrorCodes.Unauthorized, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "未处理异常: {Path}", context.Request.Path);
            await WriteAsync(context, ErrorCodes.SystemError, "系统繁忙，请稍后重试");
        }
    }

    private static async Task WriteAsync(HttpContext context, int code, string message)
    {
        if (context.Response.HasStarted) return;
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = "application/json; charset=utf-8";
        var payload = ApiResponse.Fail(code, message);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        }));
    }
}
