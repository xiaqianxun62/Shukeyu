namespace ShukeyuNet.Api.Dtos;

/// <summary>新增 / 编辑会费方案；不传 enabled 按启用处理</summary>
public sealed record FeePlanPayload(
    string? Name,
    decimal? Amount,
    DateOnly? PeriodStart,
    DateOnly? PeriodEnd,
    string? Remark = null,
    int? Enabled = null);

/// <summary>会费方案列表项：方案本身 + 已生成账单的收缴情况</summary>
public sealed record FeePlanDto(
    long Id,
    string Name,
    decimal Amount,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string? Remark,
    int Enabled,
    long TotalCount,
    long PaidCount,
    long UnpaidCount,
    decimal PaidAmount,
    decimal UnpaidAmount);

/// <summary>一张账单（我的账单 / 管理端欠费名单通用）</summary>
public sealed record FeeRecordDto(
    long Id,
    long UserId,
    string? UserName,
    string Category,
    long? PlanId,
    long? GameId,
    string Title,
    decimal Amount,
    int Status,
    string? PaidMethod,
    DateTime? PaidTime,
    string? Remark,
    DateTime CreateTime,
    bool Mine);

public sealed record FeeDebtorDto(long UserId, string? UserName, long Count, decimal Amount);

public sealed record FeeSummaryDto(
    decimal UnpaidAmount,
    decimal PaidAmount,
    long UnpaidCount,
    long PaidCount,
    long MemberCount,
    List<FeeDebtorDto> Debtors);

public sealed record BillRunDto(int Created, int Skipped, int Total, bool FallbackAllMembers);

/// <summary>按球局生成 AA 分摊账单：送本场总额，人均由后端按报名人数算</summary>
public sealed record GameSplitPayload(decimal? TotalAmount, string? Remark = null);
