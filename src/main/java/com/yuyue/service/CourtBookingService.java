package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.CourtBookingRequest;
import com.yuyue.dto.CourtBookingView;
import com.yuyue.dto.CourtDayBoard;
import com.yuyue.entity.Court;
import com.yuyue.entity.CourtBooking;
import com.yuyue.entity.User;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.CourtBookingMapper;
import com.yuyue.mapper.CourtMapper;
import com.yuyue.mapper.UserMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDate;
import java.time.LocalTime;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

/**
 * 球场预定：把「哪片场、哪天的哪个时段、被谁占了」变成可查询的事实。
 * <p>
 * 三条规则写在这里而不是前端：
 * <ul>
 *   <li>时段由场地配置（开放时间 + 时段长度）切分，前端只负责画格子；</li>
 *   <li>同一片场同一时段只能有一条有效预定，由唯一键兜底，并发下单只有一个人成功；</li>
 *   <li>同一个人同一时段不能同时占两片场（线下也不可能同时打两场）。</li>
 * </ul>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class CourtBookingService {

    private static final DateTimeFormatter HM = DateTimeFormatter.ofPattern("HH:mm");

    /** 我的预定最多回看多少条：够展示近期与历史，不把整张表拉回前端 */
    private static final int MINE_LIMIT = 60;

    private final CourtMapper courtMapper;
    private final CourtBookingMapper bookingMapper;
    private final UserMapper userMapper;
    private final PermissionService permissionService;

    /**
     * 某天的时段盘面。
     *
     * @param currentUserId 当前登录用户（接口已要求登录）
     * @param date          日期，为空取今天
     */
    public CourtDayBoard board(Long currentUserId, LocalDate date) {
        LocalDate today = LocalDate.now();
        LocalDate target = date == null ? today : date;
        boolean admin = currentUserId != null
                && permissionService.hasPermission(currentUserId, PermissionService.P_COURT_MANAGE);

        List<Court> courts = courtMapper.selectList(new LambdaQueryWrapper<Court>()
                .eq(Court::getEnabled, 1)
                .orderByAsc(Court::getSort)
                .orderByAsc(Court::getId));

        // 可预定日期：取所有场地里最大的提前天数，日期条由前端统一展示，具体场地再各自约束
        int maxAhead = courts.stream()
                .map(c -> c.getBookingDaysAhead() == null ? 7 : c.getBookingDaysAhead())
                .max(Integer::compareTo)
                .orElse(7);
        List<String> dates = new ArrayList<>();
        for (int i = 0; i <= maxAhead; i++) {
            dates.add(today.plusDays(i).toString());
        }

        if (courts.isEmpty()) {
            return new CourtDayBoard(target.toString(), today.toString(), dates, List.of());
        }

        List<Long> ids = courts.stream().map(Court::getId).toList();
        List<CourtBooking> bookings = bookingMapper.selectList(new LambdaQueryWrapper<CourtBooking>()
                .eq(CourtBooking::getBookingDate, target)
                .in(CourtBooking::getCourtId, ids));

        Map<Long, List<CourtBooking>> byCourt = new HashMap<>();
        for (CourtBooking b : bookings) {
            byCourt.computeIfAbsent(b.getCourtId(), k -> new ArrayList<>()).add(b);
        }
        Map<Long, String> names = admin ? userNames(bookings.stream().map(CourtBooking::getUserId).toList())
                : Map.of();

        LocalTime now = LocalTime.now();
        List<CourtDayBoard.CourtBoard> rows = new ArrayList<>();
        for (Court court : courts) {
            List<CourtBooking> mine = byCourt.getOrDefault(court.getId(), List.of());
            boolean bookingEnabled = court.getBookingEnabled() != null && court.getBookingEnabled() == 1;
            boolean dateInRange = isDateInRange(court, target, today);

            List<CourtDayBoard.Slot> slots = new ArrayList<>();
            for (LocalTime start : slotStarts(court)) {
                LocalTime end = start.plusMinutes(slotMinutes(court));
                boolean past = target.equals(today) && !start.isAfter(now);
                CourtBooking hit = findSlot(mine, start);
                String status;
                Long bookingId = null;
                String owner = null;
                String remark = null;
                if (!bookingEnabled) {
                    status = "CLOSED";
                } else if (past) {
                    status = "PAST";
                } else if (hit == null) {
                    status = "FREE";
                } else {
                    bookingId = hit.getId();
                    remark = hit.getRemark();
                    boolean isMine = hit.getUserId().equals(currentUserId);
                    status = isMine ? "MINE" : "TAKEN";
                    // 别人的预定只暴露「被占」，管理员与本人才能看到是谁
                    owner = admin || isMine ? names.getOrDefault(hit.getUserId(), displayName(hit.getUserId())) : null;
                }
                slots.add(new CourtDayBoard.Slot(format(start), format(end), status, bookingId, owner, remark));
            }

            rows.add(new CourtDayBoard.CourtBoard(
                    court.getId(), court.getName(), court.getAddress(),
                    format(court.getOpenTime()), format(court.getCloseTime()), slotMinutes(court),
                    bookingEnabled, bookingEnabled && dateInRange, mine.size(), slots));
        }
        return new CourtDayBoard(target.toString(), today.toString(), dates, rows);
    }

    /** 预定一个时段 */
    @Transactional
    public CourtBookingView book(Long userId, CourtBookingRequest req) {
        Court court = courtMapper.selectById(req.getCourtId());
        if (court == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "球场不存在");
        }
        if (court.getEnabled() == null || court.getEnabled() != 1) {
            throw new BizException(ErrorCode.PARAM_ERROR, "该球场已停用，暂停预定");
        }
        if (court.getBookingEnabled() == null || court.getBookingEnabled() != 1) {
            throw new BizException(ErrorCode.PARAM_ERROR, "该球场未开放线上预定");
        }

        LocalDate today = LocalDate.now();
        LocalDate date = req.getBookingDate();
        if (!isDateInRange(court, date, today)) {
            int ahead = court.getBookingDaysAhead() == null ? 7 : court.getBookingDaysAhead();
            throw new BizException(ErrorCode.PARAM_ERROR,
                    date.isBefore(today) ? "不能预定过去的日期" : "最多只能提前 " + ahead + " 天预定");
        }

        LocalTime start = LocalTime.parse(req.getStartTime(), HM);
        if (!slotStarts(court).contains(start)) {
            throw new BizException(ErrorCode.PARAM_ERROR, "时段不在开放时间内，请重新选择");
        }
        LocalTime end = start.plusMinutes(slotMinutes(court));
        if (date.equals(today) && !start.isAfter(LocalTime.now())) {
            throw new BizException(ErrorCode.PARAM_ERROR, "该时段已开始，无法预定");
        }

        // 同一人同一时段不能占两片场：线下不可能同时打两场，线上也不该允许
        long overlap = bookingMapper.selectCount(new LambdaQueryWrapper<CourtBooking>()
                .eq(CourtBooking::getUserId, userId)
                .eq(CourtBooking::getBookingDate, date)
                .lt(CourtBooking::getStartTime, end)
                .gt(CourtBooking::getEndTime, start));
        if (overlap > 0) {
            throw new BizException(ErrorCode.PARAM_ERROR, "你在该时段已有其他球场预定");
        }

        CourtBooking booking = new CourtBooking();
        booking.setCourtId(court.getId());
        booking.setUserId(userId);
        booking.setBookingDate(date);
        booking.setStartTime(start);
        booking.setEndTime(end);
        booking.setContact(trimToNull(req.getContact()));
        booking.setRemark(trimToNull(req.getRemark()));
        booking.setDeleted(0);
        try {
            bookingMapper.insert(booking);
        } catch (DuplicateKeyException e) {
            // 两个人在同一秒点了同一个格子：唯一键只会放行一个，另一个给出人话
            throw new BizException(ErrorCode.PARAM_ERROR, "手慢了，该时段刚被预定，请换一个");
        }
        log.info("球场预定成功 bookingId={} courtId={} userId={} {} {}",
                booking.getId(), court.getId(), userId, date, format(start));
        return toView(booking, court, null, true, false);
    }

    /** 取消预定：本人或持 court:manage 者可取消；已结束的时段不允许取消（保留运营记录） */
    @Transactional
    public void cancel(Long userId, Long bookingId) {
        CourtBooking booking = bookingMapper.selectById(bookingId);
        if (booking == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "预定不存在或已取消");
        }
        boolean mine = booking.getUserId().equals(userId);
        if (!mine && !permissionService.hasPermission(userId, PermissionService.P_COURT_MANAGE)) {
            throw new BizException(ErrorCode.FORBIDDEN, "只能取消自己的预定");
        }
        if (isFinished(booking)) {
            throw new BizException(ErrorCode.PARAM_ERROR, "该时段已结束，无法取消");
        }
        bookingMapper.deleteById(bookingId);
        log.info("球场预定取消 bookingId={} operator={} 本人={}", bookingId, userId, mine);
    }

    /** 我的预定：未来在前、历史在后，各按时间排序 */
    public List<CourtBookingView> mine(Long userId) {
        List<CourtBooking> rows = bookingMapper.selectList(new LambdaQueryWrapper<CourtBooking>()
                .eq(CourtBooking::getUserId, userId)
                .orderByDesc(CourtBooking::getBookingDate)
                .orderByDesc(CourtBooking::getStartTime)
                .last("limit " + MINE_LIMIT));
        Map<Long, Court> courts = courts(rows);
        return rows.stream()
                .map(b -> toView(b, courts.get(b.getCourtId()), null, true, false))
                .sorted(Comparator.comparing(CourtBookingView::bookingDate)
                        .thenComparing(CourtBookingView::startTime))
                .toList();
    }

    /** 管理端：某天的全部预定（可选某片场），带预定人姓名 */
    public List<CourtBookingView> dayBookings(Long operatorId, LocalDate date, Long courtId) {
        permissionService.requirePermission(operatorId, PermissionService.P_COURT_MANAGE);
        LocalDate target = date == null ? LocalDate.now() : date;
        List<CourtBooking> rows = bookingMapper.selectList(new LambdaQueryWrapper<CourtBooking>()
                .eq(CourtBooking::getBookingDate, target)
                .eq(courtId != null, CourtBooking::getCourtId, courtId)
                .orderByAsc(CourtBooking::getCourtId)
                .orderByAsc(CourtBooking::getStartTime));
        Map<Long, Court> courts = courts(rows);
        Map<Long, String> names = userNames(rows.stream().map(CourtBooking::getUserId).toList());
        return rows.stream()
                .map(b -> toView(b, courts.get(b.getCourtId()),
                        names.getOrDefault(b.getUserId(), displayName(b.getUserId())),
                        b.getUserId().equals(operatorId), true))
                .toList();
    }

    /**
     * 各片场今天起还有多少有效预定（管理端列表用）。
     * <p>
     * 一次查询在应用层聚合，避免每行一次 count；也避免 Controller 直接注入 Mapper。
     */
    public Map<Long, Long> countUpcomingByCourt(List<Long> courtIds) {
        Map<Long, Long> counts = new HashMap<>();
        if (courtIds == null || courtIds.isEmpty()) {
            return counts;
        }
        List<CourtBooking> rows = bookingMapper.selectList(new LambdaQueryWrapper<CourtBooking>()
                .select(CourtBooking::getCourtId)
                .in(CourtBooking::getCourtId, courtIds)
                .ge(CourtBooking::getBookingDate, LocalDate.now()));
        for (CourtBooking b : rows) {
            counts.merge(b.getCourtId(), 1L, Long::sum);
        }
        return counts;
    }

    /* ---------- 时段计算 ---------- */

    /** 把开放时间按 slot_minutes 切分成时段起点；结束时间放不下一个完整时段就不出这一格 */
    static List<LocalTime> slotStarts(Court court) {
        int slot = slotMinutes(court);
        LocalTime open = court.getOpenTime() == null ? LocalTime.of(8, 0) : court.getOpenTime();
        LocalTime close = court.getCloseTime() == null ? LocalTime.of(22, 0) : court.getCloseTime();
        List<LocalTime> starts = new ArrayList<>();
        for (LocalTime t = open; !t.plusMinutes(slot).isAfter(close); t = t.plusMinutes(slot)) {
            starts.add(t);
        }
        return starts;
    }

    static int slotMinutes(Court court) {
        Integer slot = court.getSlotMinutes();
        return slot == null || slot <= 0 ? 60 : slot;
    }

    private boolean isDateInRange(Court court, LocalDate date, LocalDate today) {
        int ahead = court.getBookingDaysAhead() == null ? 7 : court.getBookingDaysAhead();
        return !date.isBefore(today) && !date.isAfter(today.plusDays(ahead));
    }

    private CourtBooking findSlot(List<CourtBooking> rows, LocalTime start) {
        for (CourtBooking b : rows) {
            if (start.equals(b.getStartTime())) {
                return b;
            }
        }
        return null;
    }

    /** 时段是否已结束：日期早于今天，或就是今天且已过结束时间 */
    private boolean isFinished(CourtBooking b) {
        LocalDate today = LocalDate.now();
        if (b.getBookingDate().isBefore(today)) {
            return true;
        }
        return b.getBookingDate().equals(today) && !b.getEndTime().isAfter(LocalTime.now());
    }

    /* ---------- 组装 ---------- */

    private CourtBookingView toView(CourtBooking b, Court court, String userName, boolean mine, boolean admin) {
        return new CourtBookingView(
                b.getId(),
                b.getCourtId(),
                court == null ? null : court.getName(),
                b.getUserId(),
                userName,
                b.getBookingDate().toString(),
                format(b.getStartTime()),
                format(b.getEndTime()),
                b.getContact(),
                b.getRemark(),
                b.getCreateTime(),
                mine,
                (mine || admin) && !isFinished(b));
    }

    private Map<Long, Court> courts(List<CourtBooking> rows) {
        Set<Long> ids = new HashSet<>();
        rows.forEach(b -> ids.add(b.getCourtId()));
        Map<Long, Court> map = new HashMap<>();
        if (ids.isEmpty()) {
            return map;
        }
        for (Court c : courtMapper.selectBatchIds(ids)) {
            map.put(c.getId(), c);
        }
        return map;
    }

    /** 预定人展示名：优先昵称，其次姓名；两者都没有就只显示 ID，绝不下发账号 */
    private Map<Long, String> userNames(List<Long> userIds) {
        Set<Long> ids = new HashSet<>(userIds);
        Map<Long, String> map = new HashMap<>();
        if (ids.isEmpty()) {
            return map;
        }
        for (User u : userMapper.selectBatchIds(ids)) {
            String name = u.getNickname() == null || u.getNickname().isBlank() ? u.getName() : u.getNickname();
            if (name != null && !name.isBlank()) {
                map.put(u.getId(), name);
            }
        }
        return map;
    }

    private String displayName(Long userId) {
        return "会员" + userId;
    }

    private static String format(LocalTime time) {
        return time == null ? null : time.format(HM);
    }

    private static String trimToNull(String s) {
        if (s == null) {
            return null;
        }
        String t = s.trim();
        return t.isEmpty() ? null : t;
    }
}
