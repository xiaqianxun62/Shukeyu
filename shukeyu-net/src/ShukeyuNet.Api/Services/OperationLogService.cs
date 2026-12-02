using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Data;

namespace ShukeyuNet.Api.Services;

public sealed record OperationLogQueryDto(
    long Id, long? UserId, string Module, string Operation, string Method, string Path,
    string? Parameters, string? Result, bool Success, string? ErrorMessage, string? Ip,
    long DurationMs, DateTime CreateTime);

public sealed class OperationLogService(AppDbContext db)
{
    public async Task WriteAsync(
        string module,
        string operation,
        string method,
        string path,
        string? parameters,
        string? result,
        bool success,
        string? errorMessage,
        string? ip,
        long durationMs,
        long? userId)
    {
        db.OperationLogs.Add(new OperationLog
        {
            UserId = userId,
            Module = Trim(module, 64),
            Operation = Trim(operation, 128),
            Method = Trim(method, 16),
            Path = Trim(path, 255),
            Parameters = parameters is null ? null : Trim(parameters, 4000),
            Result = result is null ? null : Trim(result, 4000),
            Success = success,
            ErrorMessage = errorMessage is null ? null : Trim(errorMessage, 500),
            Ip = ip is null ? null : Trim(ip, 64),
            DurationMs = durationMs,
            CreateTime = DateTime.Now,
        });
        await db.SaveChangesAsync();
    }

    public async Task<List<OperationLogQueryDto>> PageAsync(
        long? userId = null, string? module = null, bool? success = null,
        DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 20)
    {
        var query = db.OperationLogs.AsQueryable();
        if (userId.HasValue) query = query.Where(x => x.UserId == userId.Value);
        if (!string.IsNullOrWhiteSpace(module)) query = query.Where(x => x.Module == module!.Trim());
        if (success.HasValue) query = query.Where(x => x.Success == success.Value);
        if (from.HasValue) query = query.Where(x => x.CreateTime >= from.Value);
        if (to.HasValue) query = query.Where(x => x.CreateTime <= to.Value);
        var current = Math.Max(1, page);
        var size = Math.Clamp(pageSize, 1, 100);
        var rows = await query.OrderByDescending(x => x.CreateTime)
            .Skip((current - 1) * size).Take(size).ToListAsync();
        return rows.Select(x => new OperationLogQueryDto(
            x.Id, x.UserId, x.Module, x.Operation, x.Method, x.Path, x.Parameters, x.Result,
            x.Success, x.ErrorMessage, x.Ip, x.DurationMs, x.CreateTime)).ToList();
    }

    private static string Trim(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
