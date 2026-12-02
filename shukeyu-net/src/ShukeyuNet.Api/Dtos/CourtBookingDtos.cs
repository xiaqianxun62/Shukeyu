namespace ShukeyuNet.Api.Dtos;

/// <summary>预定请求：只送起点；结束时间由场地 slotMinutes 推算（与 Java 一致，endTime 仅作兼容占位）。</summary>
public sealed record CourtBookingRequest(
    long? CourtId = null,
    DateOnly? BookingDate = null,
    string? StartTime = null,
    string? EndTime = null,
    string? Contact = null,
    string? Remark = null);

public sealed record CourtBookingView(
    long Id,
    long CourtId,
    string? CourtName,
    long UserId,
    string? UserName,
    string BookingDate,
    string StartTime,
    string EndTime,
    string? Contact,
    string? Remark,
    DateTime CreateTime,
    bool Mine,
    bool Cancellable);

public sealed record CourtBoard(
    long CourtId,
    string CourtName,
    string? Address,
    string OpenTime,
    string CloseTime,
    int SlotMinutes,
    bool BookingEnabled,
    bool Bookable,
    int BookedCount,
    IReadOnlyList<CourtSlotDto> Slots);

public sealed record CourtSlotDto(
    string StartTime,
    string EndTime,
    string Status,
    long? BookingId,
    string? Owner,
    string? Remark);

public sealed record CourtDayBoard(
    string Date,
    string Today,
    IReadOnlyList<string> BookingDates,
    IReadOnlyList<CourtBoard> Courts);
