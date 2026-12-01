using System.Security.Claims;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Common;

/// <summary>记录 GET 请求访问日志；写库失败不影响业务响应。</summary>
public sealed class VisitLogMiddleware(RequestDelegate next, IServiceScopeFactory scopeFactory)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (HttpMethods.IsGet(context.Request.Method))
        {
            var path = context.Request.Path.Add(context.Request.QueryString).ToString();
            var ip = ResolveIp(context);
            var userAgent = context.Request.Headers.UserAgent.ToString();
            var referer = context.Request.Headers.Referer.ToString();
            var claim = context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                        ?? context.User?.FindFirst("sub")?.Value;
            var userId = long.TryParse(claim, out var id) ? id : (long?)null;

            using var scope = scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<VisitLogService>();
            await service.RecordAsync(ip, userId, context.Request.Method, path, userAgent, referer);
        }
        await next(context);
    }

    private static string ResolveIp(HttpContext context)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var first = forwarded.Split(',')[0].Trim();
            if (first.Length > 0 && !first.Equals("unknown", StringComparison.OrdinalIgnoreCase)) return first;
        }
        var real = context.Request.Headers["X-Real-IP"].ToString().Trim();
        if (real.Length > 0 && !real.Equals("unknown", StringComparison.OrdinalIgnoreCase)) return real;
        return context.Connection.RemoteIpAddress?.ToString() ?? "";
    }
}
