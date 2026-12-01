using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>俱乐部文化时间线：数据库版 CRUD，公开只读。</summary>
public sealed class CultureTimelineService(AppDbContext db)
{
    public async Task<List<CultureTimelineDto>> ListAsync() =>
        await db.CultureTimelines
            .OrderBy(x => x.EventDate)
            .ThenBy(x => x.Id)
            .Select(x => new CultureTimelineDto(
                x.Id, x.EventDate, x.Title, x.Description, x.Tag, x.Photos,
                x.CreatedBy, x.CreateTime, x.UpdateTime))
            .ToListAsync();

    public async Task<CultureTimelineDto> GetAsync(long id)
    {
        var row = await FindAsync(id);
        return ToDto(row);
    }

    public async Task<CultureTimelineDto> CreateAsync(CultureTimelinePayload payload, long operatorId)
    {
        Validate(payload);
        var now = DateTime.Now;
        var row = new CultureTimeline
        {
            EventDate = payload.EventDate,
            Title = payload.Title.Trim(),
            Description = NullIfBlank(payload.Description),
            Tag = NullIfBlank(payload.Tag),
            Photos = NullIfBlank(payload.Photos),
            CreatedBy = operatorId,
            CreateTime = now,
            UpdateTime = now,
        };
        db.CultureTimelines.Add(row);
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task<CultureTimelineDto> UpdateAsync(long id, CultureTimelinePayload payload, long operatorId)
    {
        Validate(payload);
        var row = await FindAsync(id);
        row.EventDate = payload.EventDate;
        row.Title = payload.Title.Trim();
        row.Description = NullIfBlank(payload.Description);
        row.Tag = NullIfBlank(payload.Tag);
        row.Photos = NullIfBlank(payload.Photos);
        row.CreatedBy = operatorId;
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task DeleteAsync(long id)
    {
        var row = await FindAsync(id);
        row.Deleted = true;
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    private async Task<CultureTimeline> FindAsync(long id) =>
        await db.CultureTimelines.FirstOrDefaultAsync(x => x.Id == id)
        ?? throw new BizException(ErrorCodes.NotFound, "时间线条目不存在");

    private static void Validate(CultureTimelinePayload payload)
    {
        if (string.IsNullOrWhiteSpace(payload.Title))
        {
            throw new BizException(ErrorCodes.ParamError, "事件标题不能为空");
        }
        if (payload.Title.Trim().Length > 100)
        {
            throw new BizException(ErrorCodes.ParamError, "事件标题不能超过 100 字");
        }
        if ((payload.Description?.Length ?? 0) > 2000)
        {
            throw new BizException(ErrorCodes.ParamError, "事件描述不能超过 2000 字");
        }
        if ((payload.Tag?.Length ?? 0) > 32)
        {
            throw new BizException(ErrorCodes.ParamError, "标签不能超过 32 字");
        }
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CultureTimelineDto ToDto(CultureTimeline x) => new(
        x.Id, x.EventDate, x.Title, x.Description, x.Tag, x.Photos,
        x.CreatedBy, x.CreateTime, x.UpdateTime);
}
