using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class FeeService(AppDbContext db)
{
    private const int ListLimit = 500;
    private const string CategoryDues = "DUES";
    private const string CategoryGame = "GAME";
    private const int StatusUnpaid = 0;
    private const int StatusPaid = 1;

    public async Task<List<FeePlanDto>> PlansAsync()
    {
        var plans = await db.FeePlans
            .OrderByDescending(x => x.PeriodStart).ThenByDescending(x => x.Id).ToListAsync();
        if (plans.Count == 0) return [];

        var ids = plans.Select(x => x.Id).ToList();
        var records = await db.FeeRecords
            .Where(x => x.Category == CategoryDues && x.PlanId.HasValue && ids.Contains(x.PlanId.Value))
            .ToListAsync();
        var byPlan = records.GroupBy(x => x.PlanId!.Value).ToDictionary(x => x.Key, x => x.ToList());
        return plans.Select(p => ToPlanView(p, byPlan.GetValueOrDefault(p.Id, []))).ToList();
    }

    public async Task<FeePlanDto> CreatePlanAsync(FeePlanPayload payload)
    {
        ValidatePlan(payload);
        await EnsureNameAvailableAsync(null, payload.Name!);
        var now = DateTime.Now;
        var plan = new FeePlan
        {
            Name = payload.Name!.Trim(),
            Amount = Money(payload.Amount!.Value),
            PeriodStart = payload.PeriodStart!.Value,
            PeriodEnd = payload.PeriodEnd!.Value,
            Remark = NullIfBlank(payload.Remark),
            Enabled = payload.Enabled.GetValueOrDefault(1) != 0,
            CreateTime = now,
            UpdateTime = now,
        };
        db.FeePlans.Add(plan);
        await db.SaveChangesAsync();
        return ToPlanView(plan, []);
    }

    public async Task<FeePlanDto> UpdatePlanAsync(long id, FeePlanPayload payload)
    {
        var plan = await FindPlanAsync(id);
        ValidatePlan(payload);
        await EnsureNameAvailableAsync(id, payload.Name!);
        plan.Name = payload.Name!.Trim();
        plan.Amount = Money(payload.Amount!.Value);
        plan.PeriodStart = payload.PeriodStart!.Value;
        plan.PeriodEnd = payload.PeriodEnd!.Value;
        plan.Remark = NullIfBlank(payload.Remark);
        if (payload.Enabled.HasValue) plan.Enabled = payload.Enabled.Value != 0;
        plan.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return ToPlanView(plan, []);
    }

    public async Task DeletePlanAsync(long id)
    {
        var plan = await FindPlanAsync(id);
        var bills = await db.FeeRecords.CountAsync(x => x.PlanId == id);
        if (bills > 0)
            throw new BizException(ErrorCodes.ParamError,
                $"该方案已生成 {bills} 张账单，删除会让账单失去依据，请改为「停用」");
        plan.Deleted = true;
        plan.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task<BillRunDto> GenerateBillsAsync(long planId)
    {
        var plan = await FindPlanAsync(planId);
        if (!plan.Enabled) throw new BizException(ErrorCodes.ParamError, "该方案已停用，不能生成账单");

        var verified = await db.Users.Where(x => x.IsVerified).ToListAsync();
        var fallback = verified.Count == 0;
        var targets = fallback ? await db.Users.ToListAsync() : verified;
        if (targets.Count == 0) throw new BizException(ErrorCodes.ParamError, "还没有可生成账单的会员");

        var existed = (await db.FeeRecords.Where(x => x.PlanId == planId)
            .Select(x => x.UserId).ToListAsync()).ToHashSet();
        var now = DateTime.Now;
        var created = 0;
        foreach (var user in targets)
        {
            if (existed.Contains(user.Id)) continue;
            db.FeeRecords.Add(new FeeRecord
            {
                UserId = user.Id, Category = CategoryDues, PlanId = planId, Title = plan.Name,
                Amount = Money(plan.Amount), Status = StatusUnpaid,
                CreateTime = now, UpdateTime = now,
            });
            created++;
        }
        await db.SaveChangesAsync();
        return new BillRunDto(created, targets.Count - created, targets.Count, fallback);
    }

    public async Task<List<FeeRecordDto>> RecordsAsync(long operatorId, int? status, string? category, string? keyword)
    {
        var query = db.FeeRecords.AsQueryable();
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.Category == category!);
        if (!string.IsNullOrWhiteSpace(keyword)) query = query.Where(x => EF.Functions.Like(x.Title, $"%{keyword}%"));
        var rows = await query.OrderBy(x => x.Status).ThenByDescending(x => x.CreateTime)
            .Take(ListLimit).ToListAsync();
        var names = await UserNamesAsync(rows.Select(x => x.UserId).ToList());
        return rows.Select(r => ToView(r, names.GetValueOrDefault(r.UserId), r.UserId == operatorId)).ToList();
    }

    public async Task<List<FeeRecordDto>> MineAsync(long userId)
    {
        var rows = await db.FeeRecords.Where(x => x.UserId == userId)
            .OrderBy(x => x.Status).ThenByDescending(x => x.CreateTime).Take(ListLimit).ToListAsync();
        return rows.Select(r => ToView(r, null, true)).ToList();
    }

    public async Task<FeeRecordDto> PayAsync(long operatorId, long id, string? method, string? remark)
    {
        var record = await FindRecordAsync(id);
        if (record.Status == StatusPaid)
            throw new BizException(ErrorCodes.ParamError, "这张账单已经确认收款了");
        record.Status = StatusPaid;
        record.PaidMethod = string.IsNullOrWhiteSpace(method) ? "转账" : method.Trim();
        record.PaidTime = DateTime.Now;
        record.OperatorId = operatorId;
        if (!string.IsNullOrWhiteSpace(remark)) record.Remark = remark.Trim();
        record.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        var names = await UserNamesAsync([record.UserId]);
        return ToView(record, names.GetValueOrDefault(record.UserId), record.UserId == operatorId);
    }

    public async Task UnpayAsync(long id)
    {
        var record = await FindRecordAsync(id);
        if (record.Status != StatusPaid)
            throw new BizException(ErrorCodes.ParamError, "这张账单还没收款");
        record.Status = StatusUnpaid;
        record.PaidMethod = null;
        record.PaidTime = null;
        record.OperatorId = null;
        record.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task VoidRecordAsync(long id)
    {
        var record = await FindRecordAsync(id);
        record.Deleted = true;
        record.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task<BillRunDto> SplitGameAsync(long gameId, GameSplitPayload payload)
    {
        if (!payload.TotalAmount.HasValue)
            throw new BizException(ErrorCodes.ParamError, "请填写本场总费用");
        if (payload.TotalAmount.Value <= 0)
            throw new BizException(ErrorCodes.ParamError, "总费用必须大于 0");
        if (payload.Remark is { Length: > 100 })
            throw new BizException(ErrorCodes.ParamError, "备注最多 100 字");

        var game = await db.Games.FirstOrDefaultAsync(x => x.Id == gameId)
                   ?? throw new BizException(ErrorCodes.ParamError, "球局不存在");
        var registrations = await db.Registrations.Where(x => x.GameId == gameId)
            .OrderBy(x => x.Id).ToListAsync();
        if (registrations.Count == 0)
            throw new BizException(ErrorCodes.ParamError, "该球局还没有报名，无法分摊");
        if (await db.FeeRecords.AnyAsync(x => x.GameId == gameId))
            throw new BizException(ErrorCodes.ParamError, "该球局已生成过分摊账单，如需重算请先作废原账单");

        var userIds = registrations.Select(x => x.UserId).Distinct().ToList();
        var cents = (long)Math.Round(payload.TotalAmount.Value * 100m, 0, MidpointRounding.AwayFromZero);
        var baseCents = cents / userIds.Count;
        var remainder = cents % userIds.Count;
        var title = game.Title + (game.PlayDate is null ? "" : " " + game.PlayDate!.Value.ToString("yyyy-MM-dd"));
        if (title.Length > 64) title = title[..64];

        var now = DateTime.Now;
        foreach (var (userId, i) in userIds.Select((userId, i) => (userId, i)))
        {
            var share = baseCents + (i < remainder ? 1 : 0);
            db.FeeRecords.Add(new FeeRecord
            {
                UserId = userId, Category = CategoryGame, GameId = gameId, Title = title,
                Amount = Money(share / 100m), Status = StatusUnpaid,
                Remark = NullIfBlank(payload.Remark),
                CreateTime = now, UpdateTime = now,
            });
        }
        await db.SaveChangesAsync();
        return new BillRunDto(userIds.Count, 0, userIds.Count, false);
    }

    public async Task<FeeSummaryDto> SummaryAsync()
    {
        var rows = await db.FeeRecords.Select(x => new { x.UserId, x.Amount, x.Status }).ToListAsync();
        decimal unpaid = 0, paid = 0;
        long unpaidCount = 0, paidCount = 0;
        var perPerson = new Dictionary<long, (long Count, decimal Amount)>();
        foreach (var r in rows)
        {
            if (r.Status == StatusPaid)
            {
                paid += r.Amount;
                paidCount++;
            }
            else
            {
                unpaid += r.Amount;
                unpaidCount++;
                perPerson.TryGetValue(r.UserId, out var agg);
                perPerson[r.UserId] = (agg.Count + 1, agg.Amount + r.Amount);
            }
        }
        var top = perPerson.OrderByDescending(x => x.Value.Amount).Take(5).Select(x => x.Key).ToList();
        var names = await UserNamesAsync(top);
        var debtors = top.Select(id => new FeeDebtorDto(
            id, names.GetValueOrDefault(id), perPerson[id].Count, Money(perPerson[id].Amount))).ToList();
        var members = await db.Users.CountAsync(x => x.IsVerified);
        return new FeeSummaryDto(Money(unpaid), Money(paid), unpaidCount, paidCount, members, debtors);
    }

    private async Task<FeePlan> FindPlanAsync(long id) =>
        await db.FeePlans.FirstOrDefaultAsync(x => x.Id == id)
        ?? throw new BizException(ErrorCodes.ParamError, "会费方案不存在");

    private async Task<FeeRecord> FindRecordAsync(long id) =>
        await db.FeeRecords.FirstOrDefaultAsync(x => x.Id == id)
        ?? throw new BizException(ErrorCodes.ParamError, "账单不存在");

    private async Task EnsureNameAvailableAsync(long? excludeId, string name)
    {
        var exists = await db.FeePlans.AnyAsync(x => x.Name == name.Trim() &&
            (!excludeId.HasValue || x.Id != excludeId.Value));
        if (exists) throw new BizException(ErrorCodes.ParamError, "已存在同名会费方案：" + name);
    }

    private async Task<Dictionary<long, string>> UserNamesAsync(List<long> userIds)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        var users = await db.Users.Where(x => ids.Contains(x.Id)).ToListAsync();
        return users.ToDictionary(x => x.Id, x =>
        {
            var name = string.IsNullOrWhiteSpace(x.Nickname) ? x.Name : x.Nickname!;
            return string.IsNullOrWhiteSpace(name) ? "会员" + x.Id : name;
        });
    }

    private static FeePlanDto ToPlanView(FeePlan p, List<FeeRecord> records)
    {
        var paid = records.Where(x => x.Status == StatusPaid).ToList();
        return new FeePlanDto(
            p.Id, p.Name, Money(p.Amount), p.PeriodStart, p.PeriodEnd, p.Remark, p.Enabled ? 1 : 0,
            records.Count, paid.Count, records.Count - paid.Count,
            Money(paid.Sum(x => x.Amount)),
            Money(records.Where(x => x.Status != StatusPaid).Sum(x => x.Amount)));
    }

    private static FeeRecordDto ToView(FeeRecord r, string? userName, bool mine) => new(
        r.Id, r.UserId, userName, r.Category, r.PlanId, r.GameId, r.Title, Money(r.Amount), r.Status,
        r.PaidMethod, r.PaidTime, r.Remark, r.CreateTime, mine);

    private static void ValidatePlan(FeePlanPayload payload)
    {
        if (string.IsNullOrWhiteSpace(payload.Name))
            throw new BizException(ErrorCodes.ParamError, "会费名称不能为空");
        if (payload.Name.Trim().Length > 64)
            throw new BizException(ErrorCodes.ParamError, "会费名称最多 64 字");
        if (!payload.Amount.HasValue || payload.Amount.Value <= 0)
            throw new BizException(ErrorCodes.ParamError, "金额必须大于 0");
        if (!payload.PeriodStart.HasValue)
            throw new BizException(ErrorCodes.ParamError, "请选择周期开始日期");
        if (!payload.PeriodEnd.HasValue)
            throw new BizException(ErrorCodes.ParamError, "请选择周期结束日期");
        if (payload.Remark is { Length: > 100 })
            throw new BizException(ErrorCodes.ParamError, "说明最多 100 字");
        if (payload.PeriodEnd.Value < payload.PeriodStart.Value)
            throw new BizException(ErrorCodes.ParamError, "周期结束日期不能早于开始日期");
    }

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
