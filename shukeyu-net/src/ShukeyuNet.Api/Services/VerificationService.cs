using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class VerificationService(AppDbContext db)
{
    public async Task<List<VerificationQuestionDto>> ListAsync() =>
        await db.VerificationQuestions.OrderBy(x => x.Id)
            .Select(x => new VerificationQuestionDto(x.Id, x.Question, x.Answer,
                x.Enabled ? 1 : 0, x.CreateTime, x.UpdateTime))
            .ToListAsync();

    public async Task<VerificationQuestionDto> CreateAsync(VerificationQuestionPayload payload)
    {
        Validate(payload);
        var now = DateTime.Now;
        var row = new VerificationQuestion
        {
            Question = payload.Question.Trim(),
            Answer = payload.Answer.Trim(),
            Enabled = payload.Enabled != 0,
            CreateTime = now,
            UpdateTime = now,
        };
        db.VerificationQuestions.Add(row);
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task<VerificationQuestionDto> UpdateAsync(long id, VerificationQuestionPayload payload)
    {
        Validate(payload);
        var row = await FindAsync(id);
        row.Question = payload.Question.Trim();
        row.Answer = payload.Answer.Trim();
        row.Enabled = payload.Enabled != 0;
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToDto(row);
    }

    public async Task DeleteAsync(long id)
    {
        var row = await FindAsync(id);
        row.Deleted = true;
        await db.SaveChangesAsync();
    }

    public async Task<PublicVerificationQuestionDto> RandomAsync()
    {
        var rows = await db.VerificationQuestions.Where(x => x.Enabled).ToListAsync();
        if (rows.Count == 0)
        {
            throw new BizException(ErrorCodes.NotFound, "暂无可用的认证题目");
        }
        var row = rows[Random.Shared.Next(rows.Count)];
        return new PublicVerificationQuestionDto(row.Id, row.Question, row.Enabled ? 1 : 0);
    }

    public async Task<AnswerSubmitResult> SubmitAsync(long userId, AnswerSubmitRequest request)
    {
        var row = await db.VerificationQuestions.FirstOrDefaultAsync(x => x.Id == request.QuestionId && x.Enabled)
                  ?? throw new BizException(ErrorCodes.NotFound, "题目不存在");
        var accepted = row.Answer.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var correct = accepted.Any(x => string.Equals(x, request.Answer?.Trim(), StringComparison.OrdinalIgnoreCase));
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == userId)
                   ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        if (correct && !user.IsVerified)
        {
            user.IsVerified = true;
            await db.SaveChangesAsync();
        }
        return new AnswerSubmitResult(correct, user.IsVerified);
    }

    private async Task<VerificationQuestion> FindAsync(long id) =>
        await db.VerificationQuestions.FirstOrDefaultAsync(x => x.Id == id)
        ?? throw new BizException(ErrorCodes.NotFound, "题目不存在");

    private static void Validate(VerificationQuestionPayload payload)
    {
        if (string.IsNullOrWhiteSpace(payload.Question)) throw new BizException(ErrorCodes.ParamError, "题目不能为空");
        if (string.IsNullOrWhiteSpace(payload.Answer)) throw new BizException(ErrorCodes.ParamError, "答案不能为空");
    }

    private static VerificationQuestionDto ToDto(VerificationQuestion x) => new(
        x.Id, x.Question, x.Answer, x.Enabled ? 1 : 0, x.CreateTime, x.UpdateTime);
}
