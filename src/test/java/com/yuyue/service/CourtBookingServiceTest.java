package com.yuyue.service;

import com.yuyue.dto.CourtBookingRequest;
import com.yuyue.dto.CourtDayBoard;
import com.yuyue.entity.Court;
import com.yuyue.entity.CourtBooking;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.CourtBookingMapper;
import com.yuyue.mapper.CourtMapper;
import com.yuyue.mapper.UserMapper;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.springframework.dao.DuplicateKeyException;

import java.time.LocalDate;
import java.time.LocalTime;
import java.util.List;

import static org.junit.jupiter.api.Assertions.assertDoesNotThrow;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.anyLong;
import static org.mockito.Mockito.doThrow;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

/**
 * 球场预定：时段切分与五道校验。
 * <p>
 * 这里只测「规则」——时段怎么算、什么该被拒绝——不碰数据库：
 * 唯一键兜底并发这类事情交给 V40 的 uk_court_slot_active。
 */
@ExtendWith(MockitoExtension.class)
class CourtBookingServiceTest {

    @Mock private CourtMapper courtMapper;
    @Mock private CourtBookingMapper bookingMapper;
    @Mock private UserMapper userMapper;
    @Mock private PermissionService permissionService;
    @InjectMocks private CourtBookingService service;

    private Court court(int openHour, int closeHour, int slotMinutes) {
        Court c = new Court();
        c.setId(7L);
        c.setName("一号场");
        c.setEnabled(1);
        c.setBookingEnabled(1);
        c.setOpenTime(LocalTime.of(openHour, 0));
        c.setCloseTime(LocalTime.of(closeHour, 0));
        c.setSlotMinutes(slotMinutes);
        c.setBookingDaysAhead(7);
        return c;
    }

    private CourtBookingRequest req(LocalDate date, String start) {
        CourtBookingRequest r = new CourtBookingRequest();
        r.setCourtId(7L);
        r.setBookingDate(date);
        r.setStartTime(start);
        return r;
    }

    @Test
    @DisplayName("时段切分：08-10 按 30 分钟出 4 段，放不下的尾巴不出格子")
    void buildsSlotsByConfig() {
        assertEquals(List.of(LocalTime.of(8, 0), LocalTime.of(8, 30), LocalTime.of(9, 0), LocalTime.of(9, 30)),
                CourtBookingService.slotStarts(court(8, 10, 30)));

        // 08:00-10:20、每段 60 分钟：10:00-11:00 超出结束时间，只剩两段
        Court c = court(8, 10, 60);
        c.setCloseTime(LocalTime.of(10, 20));
        assertEquals(List.of(LocalTime.of(8, 0), LocalTime.of(9, 0)),
                CourtBookingService.slotStarts(c));
    }

    @Test
    @DisplayName("预定成功：结束时间由场地时段长度推算，本人可见")
    void booksFreeSlot() {
        when(courtMapper.selectById(7L)).thenReturn(court(8, 22, 60));
        when(bookingMapper.selectCount(any())).thenReturn(0L);

        var view = service.book(3L, req(LocalDate.now().plusDays(1), "19:00"));

        assertEquals("19:00", view.startTime());
        assertEquals("20:00", view.endTime());
        assertEquals("一号场", view.courtName());
        assertTrue(view.mine());
        assertTrue(view.cancellable());
    }

    @Test
    @DisplayName("拒绝：过去的日期、超出提前天数、非分割点的时段")
    void rejectsInvalidWindow() {
        when(courtMapper.selectById(7L)).thenReturn(court(8, 22, 60));

        BizException past = assertThrows(BizException.class,
                () -> service.book(3L, req(LocalDate.now().minusDays(1), "19:00")));
        assertTrue(past.getMessage().contains("过去"));

        BizException tooFar = assertThrows(BizException.class,
                () -> service.book(3L, req(LocalDate.now().plusDays(9), "19:00")));
        assertTrue(tooFar.getMessage().contains("提前"));

        BizException misaligned = assertThrows(BizException.class,
                () -> service.book(3L, req(LocalDate.now().plusDays(1), "19:30")));
        assertTrue(misaligned.getMessage().contains("开放时间"));
    }

    @Test
    @DisplayName("拒绝：场地未开放预定 / 已停用")
    void rejectsClosedCourt() {
        Court disabled = court(8, 22, 60);
        disabled.setBookingEnabled(0);
        when(courtMapper.selectById(7L)).thenReturn(disabled);
        BizException e = assertThrows(BizException.class,
                () -> service.book(3L, req(LocalDate.now().plusDays(1), "19:00")));
        assertTrue(e.getMessage().contains("未开放"));

        Court off = court(8, 22, 60);
        off.setEnabled(0);
        when(courtMapper.selectById(7L)).thenReturn(off);
        assertThrows(BizException.class,
                () -> service.book(3L, req(LocalDate.now().plusDays(1), "19:00")));
    }

    @Test
    @DisplayName("拒绝：同一人在该时段已占了另一片场")
    void rejectsUserDoubleBooking() {
        when(courtMapper.selectById(7L)).thenReturn(court(8, 22, 60));
        when(bookingMapper.selectCount(any())).thenReturn(1L); // 自己已有重叠预定

        BizException e = assertThrows(BizException.class,
                () -> service.book(3L, req(LocalDate.now().plusDays(1), "19:00")));
        assertTrue(e.getMessage().contains("已有其他球场预定"));
    }

    @Test
    @DisplayName("并发抢同一格：数据库唯一键冲突转成可读提示")
    void convertsDuplicateKey() {
        when(courtMapper.selectById(7L)).thenReturn(court(8, 22, 60));
        when(bookingMapper.selectCount(any())).thenReturn(0L);
        doThrow(new DuplicateKeyException("uk_court_slot_active"))
                .when(bookingMapper).insert(any(CourtBooking.class));

        BizException e = assertThrows(BizException.class,
                () -> service.book(3L, req(LocalDate.now().plusDays(1), "19:00")));
        assertTrue(e.getMessage().contains("刚被预定"));
    }

    @Test
    @DisplayName("取消：非本人且无 court:manage 拒绝；本人放行")
    void cancelOnlyOwnBooking() {
        CourtBooking others = new CourtBooking();
        others.setId(11L);
        others.setCourtId(7L);
        others.setUserId(9L);
        others.setBookingDate(LocalDate.now().plusDays(1));
        others.setStartTime(LocalTime.of(19, 0));
        others.setEndTime(LocalTime.of(20, 0));
        when(bookingMapper.selectById(11L)).thenReturn(others);
        when(permissionService.hasPermission(5L, PermissionService.P_COURT_MANAGE)).thenReturn(false);

        assertThrows(BizException.class, () -> service.cancel(5L, 11L));
        verify(bookingMapper, never()).deleteById(anyLong());

        when(permissionService.hasPermission(5L, PermissionService.P_COURT_MANAGE)).thenReturn(true);
        assertDoesNotThrow(() -> service.cancel(5L, 11L));
        verify(bookingMapper).deleteById(11L);
    }

    @Test
    @DisplayName("取消：已结束的时段不允许取消，保留运营记录")
    void cannotCancelFinishedSlot() {
        CourtBooking old = new CourtBooking();
        old.setId(12L);
        old.setCourtId(7L);
        old.setUserId(5L);
        old.setBookingDate(LocalDate.now().minusDays(1));
        old.setStartTime(LocalTime.of(19, 0));
        old.setEndTime(LocalTime.of(20, 0));
        when(bookingMapper.selectById(12L)).thenReturn(old);

        BizException e = assertThrows(BizException.class, () -> service.cancel(5L, 12L));
        assertTrue(e.getMessage().contains("已结束"));
    }

    @Test
    @DisplayName("盘面：普通会员看不到别人的预定人，只看到「已占用」")
    void boardMasksOtherOwner() {
        when(courtMapper.selectList(any())).thenReturn(List.of(court(8, 10, 60)));
        when(permissionService.hasPermission(3L, PermissionService.P_COURT_MANAGE)).thenReturn(false);

        CourtBooking taken = new CourtBooking();
        taken.setId(21L);
        taken.setCourtId(7L);
        taken.setUserId(9L);
        taken.setBookingDate(LocalDate.now().plusDays(1));
        taken.setStartTime(LocalTime.of(8, 0));
        taken.setEndTime(LocalTime.of(9, 0));
        when(bookingMapper.selectList(any())).thenReturn(List.of(taken));

        CourtDayBoard board = service.board(3L, LocalDate.now().plusDays(1));
        CourtDayBoard.CourtBoard row = board.courts().get(0);
        assertEquals(2, row.slots().size());
        assertEquals("TAKEN", row.slots().get(0).status());
        assertNull(row.slots().get(0).owner(), "普通会员不该看到别人是谁定的");
        assertEquals("FREE", row.slots().get(1).status());
        assertEquals("08:00", row.openTime());
    }
}
