using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;
using CultureInfo = System.Globalization.CultureInfo;

namespace ShukeyuNet.Api.Services;

public sealed class CourtBookingService(
    AppDbContext db,
    PermissionService permissions,
    ILogger<CourtBookingService> logger)
{
    private const int MineLimit = 60;
    private static readonly Regex TimePattern = new(@"^([01]\d|2[0-3]):[0-5]\d$", RegexOptions.Compiled);

    public async Task<CourtDayBoard> BoardAsync(long userId, DateOnly? date)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var target = date ?? today;
        var admin = (await permissions.GetCodesAsync(userId)).Contains(PermissionService.ManageCourt);

        var courts = await db.Courts.Where(x => x.Enabled && !x.DeleteFlag)
            .OrderBy(x => x.Sort).ThenBy(x => x.Id).ToListAsync();

        var maxAhead = courts.Count == 0 ? 7 : courts.Max(x => x.BookingDaysAhead);
        var dates = Enumerable.Range(0, maxAhead + 1).Select(i => FormatDate(today.AddDays(i))).ToList();
        if (courts.Count == 0)
            return new CourtDayBoard(FormatDate(target), FormatDate(today), dates, []);

        var ids = courts.Select(x => x.Id).ToList();
        var bookings = await db.CourtBookings
            .Where(x => x.BookingDate == target && ids.Contains(x.CourtId)).ToListAsync();
        var byCourt = bookings.GroupBy(x => x.CourtId).ToDictionary(x => x.Key, g => g.ToList());
        var names = admin ? await UserNamesAsync(bookings.Select(x => x.UserId)) : new Dictionary<long, string>();

        var now = DateTime.Now.TimeOfDay;
        var rows = new List<CourtBoard>(courts.Count);
        foreach (var court in courts)
        {
            var courtBookings = byCourt.GetValueOrDefault(court.Id) ?? new List<CourtBooking>();
            var slotMinutes = SlotMinutes(court);
            var dateInRange = IsDateInRange(court, target, today);
            var slots = new List<CourtSlotDto>();
            foreach (var start in SlotStarts(court))
            {
                var end = start + TimeSpan.FromMinutes(slotMinutes);
                var past = target == today && end <= now;
                var hit = courtBookings.FirstOrDefault(x => x.StartTime == start);
                string status;
                long? bookingId = null;
                string? owner = null;
                string? remark = null;
                if (!court.BookingEnabled) status = "CLOSED";
                else if (past) status = "PAST";
                else if (hit is null) status = "FREE";
                else
                {
                    bookingId = hit.Id;
                    remark = hit.Remark;
                    var isMine = hit.UserId == userId;
                    status = isMine ? "MINE" : "TAKEN";
                    if (admin || isMine) owner = names.GetValueOrDefault(hit.UserId) ?? DisplayName(hit.UserId);
                }
                slots.Add(new CourtSlotDto(FormatTime(start), FormatTime(end), status, bookingId, owner, remark));
            }
            rows.Add(new CourtBoard(court.Id, court.Name, court.Address,
                FormatTime(court.OpenTime), FormatTime(court.CloseTime), slotMinutes,
                court.BookingEnabled, court.BookingEnabled && dateInRange, courtBookings.Count, slots));
        }
        return new CourtDayBoard(FormatDate(target), FormatDate(today), dates, rows);
    }

    public async Task<CourtBookingView> BookAsync(long userId, CourtBookingRequest req)
    {
        if (!req.CourtId.HasValue) throw new BizException(ErrorCodes.ParamError, "请选择球场");
        if (!req.BookingDate.HasValue) throw new BizException(ErrorCodes.ParamError, "请选择日期");
        if (string.IsNullOrWhiteSpace(req.StartTime)) throw new BizException(ErrorCodes.ParamError, "请选择时段");
        var startText = req.StartTime.Trim();
        if (!TimePattern.IsMatch(startText)) throw new BizException(ErrorCodes.ParamError, "时段格式应为 HH:mm");
        if (req.Contact?.Length > 32) throw new BizException(ErrorCodes.ParamError, "联系方式最多 32 字");
        if (req.Remark?.Length > 100) throw new BizException(ErrorCodes.ParamError, "备注最多 100 字");

        var court = await db.Courts.FirstOrDefaultAsync(x => x.Id == req.CourtId.Value && !x.DeleteFlag);
        if (court is null) throw new BizException(ErrorCodes.ParamError, "球场不存在");
        if (!court.Enabled) throw new BizException(ErrorCodes.ParamError, "该球场已停用，暂停预定");
        if (!court.BookingEnabled) throw new BizException(ErrorCodes.ParamError, "该球场未开放线上预定");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var date = req.BookingDate.Value;
        if (!IsDateInRange(court, date, today))
            throw new BizException(ErrorCodes.ParamError,
                date < today ? "不能预定过去的日期" : $"最多只能提前 {court.BookingDaysAhead} 天预定");

        if (!TimeSpan.TryParseExact(startText, @"HH\:mm", CultureInfo.InvariantCulture, out var start)
            || !SlotStarts(court).Contains(start))
            throw new BizException(ErrorCodes.ParamError, "时段不在开放时间内，请重新选择");

        var end = start + TimeSpan.FromMinutes(SlotMinutes(court));
        if (end <= start) throw new BizException(ErrorCodes.ParamError, "开始时间必须早于结束时间");
        if (date == today && start <= DateTime.Now.TimeOfDay)
            throw new BizException(ErrorCodes.ParamError, "该时段已开始，无法预定");

        if (await db.CourtBookings.AnyAsync(x => x.UserId == userId && x.BookingDate == date
                                                 && x.StartTime < end && x.EndTime > start))
            throw new BizException(ErrorCodes.ParamError, "你在该时段已有其他球场预定");

        var now = DateTime.Now;
        var booking = new CourtBooking
        {
            CourtId = court.Id, UserId = userId, BookingDate = date,
            StartTime = start, EndTime = end,
            Contact = TrimToNull(req.Contact), Remark = TrimToNull(req.Remark),
            ActiveMarker = 1, Deleted = false, CreateTime = now, UpdateTime = now,
        };
        db.CourtBookings.Add(booking);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new BizException(ErrorCodes.ParamError, "手慢了，该时段刚被预定，请换一个");
        }

        logger.LogInformation("球场预定成功 bookingId={BookingId} courtId={CourtId} userId={UserId} {Date} {Start}",
            booking.Id, court.Id, userId, FormatDate(date), FormatTime(start));
        return ToView(booking, court, null, true, false);
    }

    public async Task CancelAsync(long userId, long bookingId)
    {
        var booking = await db.CourtBookings.FirstOrDefaultAsync(x => x.Id == bookingId);
        if (booking is null) throw new BizException(ErrorCodes.ParamError, "预定不存在或已取消");
        var mine = booking.UserId == userId;
        if (!mine && !(await permissions.GetCodesAsync(userId)).Contains(PermissionService.ManageCourt))
            throw new BizException(ErrorCodes.Forbidden, "只能取消自己的预定");
        if (IsFinished(booking)) throw new BizException(ErrorCodes.ParamError, "该时段已结束，无法取消");

        booking.Deleted = true;
        booking.ActiveMarker = null;
        booking.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        logger.LogInformation("球场预定取消 bookingId={BookingId} operator={Operator} 本人={Mine}", bookingId, userId, mine);
    }

    public async Task<List<CourtBookingView>> MineAsync(long userId)
    {
        var rows = await db.CourtBookings.Where(x => x.UserId == userId)
            .OrderByDescending(x => x.BookingDate).ThenByDescending(x => x.StartTime)
            .Take(MineLimit).ToListAsync();
        var courts = await CourtsAsync(rows.Select(x => x.CourtId));
        return rows.Select(x => ToView(x, courts.GetValueOrDefault(x.CourtId), null, true, false))
            .OrderBy(x => x.BookingDate).ThenBy(x => x.StartTime).ToList();
    }

    public async Task<List<CourtBookingView>> DayAsync(long operatorId, DateOnly? date, long? courtId)
    {
        await permissions.RequireAsync(operatorId, PermissionService.ManageCourt);
        var target = date ?? DateOnly.FromDateTime(DateTime.Today);
        var query = db.CourtBookings.Where(x => x.BookingDate == target);
        if (courtId.HasValue) query = query.Where(x => x.CourtId == courtId.Value);
        var rows = await query.OrderBy(x => x.CourtId).ThenBy(x => x.StartTime).ToListAsync();
        var courts = await CourtsAsync(rows.Select(x => x.CourtId));
        var names = await UserNamesAsync(rows.Select(x => x.UserId));
        return rows.Select(x => ToView(x, courts.GetValueOrDefault(x.CourtId),
            names.GetValueOrDefault(x.UserId) ?? DisplayName(x.UserId), x.UserId == operatorId, true)).ToList();
    }

    private static IEnumerable<TimeSpan> SlotStarts(Court court)
    {
        var slot = SlotMinutes(court);
        var open = (int)Math.Floor(court.OpenTime.TotalMinutes);
        var close = (int)Math.Floor(court.CloseTime.TotalMinutes);
        for (var minute = open; minute + slot <= close; minute += slot)
            yield return TimeSpan.FromMinutes(minute);
    }

    private static int SlotMinutes(Court court) => court.SlotMinutes > 0 ? court.SlotMinutes : 60;

    private static bool IsDateInRange(Court court, DateOnly date, DateOnly today) =>
        date >= today && date <= today.AddDays(court.BookingDaysAhead);

    private static bool IsFinished(CourtBooking b)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return b.BookingDate < today || (b.BookingDate == today && b.EndTime <= DateTime.Now.TimeOfDay);
    }

    private static CourtBookingView ToView(CourtBooking b, Court? court, string? userName, bool mine, bool admin) =>
        new(b.Id, b.CourtId, court?.Name, b.UserId, userName,
            FormatDate(b.BookingDate), FormatTime(b.StartTime), FormatTime(b.EndTime),
            b.Contact, b.Remark, b.CreateTime, mine, (mine || admin) && !IsFinished(b));

    private async Task<Dictionary<long, Court>> CourtsAsync(IEnumerable<long> ids)
    {
        var set = ids.Distinct().ToList();
        if (set.Count == 0) return [];
        return await db.Courts.Where(x => set.Contains(x.Id) && !x.DeleteFlag).ToDictionaryAsync(x => x.Id);
    }

    private async Task<Dictionary<long, string>> UserNamesAsync(IEnumerable<long> ids)
    {
        var set = ids.Distinct().ToList();
        if (set.Count == 0) return [];
        var users = await db.Users.Where(x => set.Contains(x.Id))
            .Select(x => new { x.Id, x.Nickname, x.Name }).ToListAsync();
        var map = new Dictionary<long, string>();
        foreach (var u in users)
        {
            var name = string.IsNullOrWhiteSpace(u.Nickname) ? u.Name : u.Nickname;
            if (!string.IsNullOrWhiteSpace(name)) map[u.Id] = name;
        }
        return map;
    }

    private static string DisplayName(long userId) => "会员" + userId;
    private static string FormatTime(TimeSpan t) => t.ToString(@"HH\:mm", CultureInfo.InvariantCulture);
    private static string FormatDate(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string? TrimToNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
