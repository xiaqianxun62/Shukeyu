using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class VisitLogService(AppDbContext db)
{
    public async Task<List<VisitLogDto>> ListAsync(string? ip, int limit)
    {
        var query = db.VisitLogs.AsQueryable();
        if (!string.IsNullOrWhiteSpace(ip))
        {
            var keyword = ip.Trim();
            query = query.Where(x => x.Ip.Contains(keyword));
        }
        var rows = await query.OrderByDescending(x => x.CreateTime)
            .Take(Math.Clamp(limit, 1, 500)).ToListAsync();
        var userIds = rows.Where(x => x.UserId.HasValue).Select(x => x.UserId!.Value).Distinct().ToList();
        var users = await db.Users.Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name);

        return rows.Select(x => new VisitLogDto(
            x.Id, x.Ip, x.UserId,
            x.UserId.HasValue && users.TryGetValue(x.UserId.Value, out var name) ? name : null,
            x.Path, x.Method, x.UserAgent, x.Referer, x.CreateTime)).ToList();
    }

    public async Task RecordAsync(string ip, long? userId, string method, string path, string userAgent, string referer)
    {
        try
        {
            db.VisitLogs.Add(new VisitLog
            {
                Ip = ip,
                UserId = userId,
                Method = method,
                Path = path,
                UserAgent = userAgent,
                Referer = referer,
                CreateTime = DateTime.Now,
            });
            await db.SaveChangesAsync();
        }
        catch
        {
            // 访问日志失败不影响正常请求
        }
    }
}
