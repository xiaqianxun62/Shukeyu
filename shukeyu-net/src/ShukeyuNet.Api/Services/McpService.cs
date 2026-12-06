using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>接收 MCP 采集到的赛事线索：按 (name, start_date) 幂等写入。</summary>
public sealed class McpService(AppDbContext db)
{
    public async Task<McpMatchResultDto> SaveAsync(McpMatchRequest request)
    {
        var name = (request.Name ?? "").Trim();
        if (name.Length < 4) throw new BizException(ErrorCodes.ParamError, "赛事名称过短");
        if (name.Length > 128) name = name[..128];

        var start = ParseDate(request.StartDate);
        var query = db.McpMatches.Where(x => x.Name == name);
        query = start.HasValue ? query.Where(x => x.StartDate == start.Value) : query.Where(x => x.StartDate == null);
        var existing = await query.FirstOrDefaultAsync();
        var duplicate = existing is not null;
        var row = existing ?? new McpMatch { CreateTime = DateTime.Now };
        row.Name = name;
        row.StartDate = start;
        row.Place = TrimToNull(request.Place, 128);
        row.Deadline = ParseDate(request.Deadline);
        row.Fee = TrimToNull(request.Fee, 64);
        row.Organizer = TrimToNull(request.Organizer, 128);
        row.Link = TrimToNull(request.Link, 512);
        row.Source = TrimToNull(request.Source, 16);
        row.UpdateTime = DateTime.Now;
        if (!duplicate) db.McpMatches.Add(row);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // 并发推送时唯一键兜底：返回既有记录即可
            var raced = await query.FirstOrDefaultAsync();
            if (raced is not null)
                return new McpMatchResultDto("duplicate", raced.Id, raced.Name);
            throw;
        }
        return new McpMatchResultDto(duplicate ? "duplicate" : "saved", row.Id, row.Name);
    }

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParse(value, out var date) ? date : null;

    private static string? TrimToNull(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}
