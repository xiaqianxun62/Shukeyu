using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Common;

/// <summary>标注写操作，记录操作人、参数摘要、结果与耗时到 operation_log。</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public class OperationLogAttribute(string module, string operation, bool logArgs = true)
    : Attribute, IAsyncActionFilter
{
    private static readonly Regex SensitivePattern = new(
        "\"(password|oldPassword|newPassword|token|secret|code)\"\\s*:\\s*\"[^\"]*\"",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!ShouldLog(context))
        {
            await next();
            return;
        }

        var sw = Stopwatch.StartNew();
        var request = context.HttpContext.Request;
        var userId = long.TryParse(
            context.HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? context.HttpContext.User.FindFirst("sub")?.Value, out var id) ? id : (long?)null;
        var ip = context.HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault()
                 ?? context.HttpContext.Request.Headers["X-Real-IP"].FirstOrDefault()
                 ?? context.HttpContext.Connection.RemoteIpAddress?.ToString();
        var arguments = logArgs ? Summarize(context.ActionArguments) : null;
        var finalModule = module == "auto"
            ? context.RouteData.Values["controller"]?.ToString() ?? "API"
            : module;
        var finalOperation = operation == "auto"
            ? context.RouteData.Values["action"]?.ToString() ?? request.Method
            : operation;

        string? result = null;
        string? error = null;
        var success = true;
        try
        {
            var executed = await next();
            result = SummarizeResult(executed.Result);
            if (executed.Exception is not null)
            {
                success = false;
                error = executed.Exception.Message;
                executed.ExceptionHandled = false;
            }
            if (executed.Result is ObjectResult { StatusCode: >= 400 } failed)
            {
                success = false;
                error = failed.Value?.ToString();
            }
        }
        catch (Exception ex)
        {
            success = false;
            error = ex.Message;
            throw;
        }
        finally
        {
            sw.Stop();
            try
            {
                var service = context.HttpContext.RequestServices.GetService<OperationLogService>();
                if (service is not null)
                {
                    await service.WriteAsync(finalModule, finalOperation, request.Method, request.Path,
                        arguments, result, success, error, ip, sw.ElapsedMilliseconds, userId);
                }
            }
            catch
            {
                // 审计写入失败不影响业务
            }
        }
    }

    protected virtual bool ShouldLog(ActionExecutingContext context) => true;

    private static string? Summarize(object? value)
    {
        if (value is null) return null;
        try
        {
            var json = JsonSerializer.Serialize(value, new JsonSerializerOptions
            {
                MaxDepth = 3,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            });
            json = SensitivePattern.Replace(json, m => m.Value.Substring(0, m.Value.IndexOf(':')) + ":\"***\"");
            return json.Length <= 2000 ? json : json[..2000];
        }
        catch
        {
            return value.ToString();
        }
    }

    private static string? SummarizeResult(IActionResult? actionResult) => actionResult switch
    {
        null => null,
        ObjectResult objectResult => Summarize(objectResult.Value),
        FileStreamResult or FileContentResult => "<文件流响应>",
        _ => "<流式响应>",
    };
}

/// <summary>全局兜底：记录所有非 GET 请求；已显式标注 OperationLog 的由标注自身记录。</summary>
public sealed class GlobalOperationLogFilter : OperationLogAttribute
{
    public GlobalOperationLogFilter() : base("auto", "auto", logArgs: true)
    {
    }

    protected override bool ShouldLog(ActionExecutingContext context)
    {
        if (string.Equals(context.HttpContext.Request.Method, "GET", StringComparison.OrdinalIgnoreCase))
            return false;
        return !context.ActionDescriptor.EndpointMetadata.OfType<OperationLogAttribute>().Any();
    }
}
