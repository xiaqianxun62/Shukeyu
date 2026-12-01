package com.yuyue.service;

import com.yuyue.common.ErrorCode;
import com.yuyue.dto.FeePlanRequest;
import com.yuyue.dto.FeeRecordView;
import com.yuyue.entity.FeePlan;
import com.yuyue.entity.FeeRecord;
import com.yuyue.entity.Game;
import com.yuyue.entity.Registration;
import com.yuyue.entity.User;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.FeePlanMapper;
import com.yuyue.mapper.FeeRecordMapper;
import com.yuyue.mapper.GameMapper;
import com.yuyue.mapper.RegistrationMapper;
import com.yuyue.mapper.UserMapper;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.Mockito.doThrow;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

/**
 * 俱乐部账本：批量出单、AA 分摊到分、收款与权限。
 */
@ExtendWith(MockitoExtension.class)
class FeeServiceTest {

    @Mock private FeePlanMapper planMapper;
    @Mock private FeeRecordMapper recordMapper;
    @Mock private UserMapper userMapper;
    @Mock private GameMapper gameMapper;
    @Mock private RegistrationMapper registrationMapper;
    @Mock private PermissionService permissionService;
    @InjectMocks private FeeService service;

    private FeePlan plan() {
        FeePlan p = new FeePlan();
        p.setId(1L);
        p.setName("2027 春季会费");
        p.setAmount(new BigDecimal("60.00"));
        p.setPeriodStart(LocalDate.of(2027, 3, 1));
        p.setPeriodEnd(LocalDate.of(2027, 7, 15));
        p.setEnabled(1);
        return p;
    }

    private User user(long id, String name) {
        User u = new User();
        u.setId(id);
        u.setName(name);
        u.setNickname(name);
        u.setIsVerified(1);
        return u;
    }

    private Registration reg(long userId) {
        Registration r = new Registration();
        r.setUserId(userId);
        return r;
    }

    @Test
    @DisplayName("出单：已认证会员各一张，已生成过的跳过")
    void generatesBillsAndSkipsExisting() {
        when(planMapper.selectById(1L)).thenReturn(plan());
        when(userMapper.selectList(any())).thenReturn(List.of(user(1L, "张三"), user(2L, "李四")));
        FeeRecord exist = new FeeRecord();
        exist.setUserId(1L);
        when(recordMapper.selectList(any())).thenReturn(List.of(exist));

        FeeService.BillRun run = service.generateBills(9L, 1L);

        assertEquals(1, run.created());
        assertEquals(1, run.skipped());
        assertEquals(2, run.total());
        ArgumentCaptor<FeeRecord> captor = ArgumentCaptor.forClass(FeeRecord.class);
        verify(recordMapper, times(1)).insert(captor.capture());
        assertEquals(2L, captor.getValue().getUserId());
        assertEquals(new BigDecimal("60.00"), captor.getValue().getAmount());
        assertEquals(FeeRecord.CATEGORY_DUES, captor.getValue().getCategory());
    }

    @Test
    @DisplayName("出单：没有认证会员时退回全体用户，避免新系统一条账单都生成不了")
    void fallsBackToAllMembers() {
        when(planMapper.selectById(1L)).thenReturn(plan());
        // 第一次查认证会员为空，第二次查全部用户
        when(userMapper.selectList(any())).thenReturn(List.of(), List.of(user(1L, "张三")));
        when(recordMapper.selectList(any())).thenReturn(List.of());

        FeeService.BillRun run = service.generateBills(9L, 1L);

        assertEquals(1, run.created());
        assertTrue(run.fallbackAllMembers());
    }

    @Test
    @DisplayName("出单：方案停用后拒绝")
    void rejectsDisabledPlan() {
        FeePlan p = plan();
        p.setEnabled(0);
        when(planMapper.selectById(1L)).thenReturn(p);

        BizException e = assertThrows(BizException.class, () -> service.generateBills(9L, 1L));
        assertTrue(e.getMessage().contains("停用"));
    }

    @Test
    @DisplayName("AA 分摊：100 元 / 3 人 = 33.34 + 33.33 + 33.33，合计刚好 100")
    void splitsAmountToTheCent() {
        Game game = new Game();
        game.setId(5L);
        game.setTitle("周三晚场");
        game.setPlayDate(LocalDate.of(2027, 3, 10));
        when(gameMapper.selectById(5L)).thenReturn(game);
        when(registrationMapper.selectList(any())).thenReturn(List.of(reg(1L), reg(2L), reg(3L)));
        when(recordMapper.selectCount(any())).thenReturn(0L);

        FeeService.BillRun run = service.splitGame(9L, 5L, new BigDecimal("100.00"), "场地费");

        assertEquals(3, run.created());
        ArgumentCaptor<FeeRecord> captor = ArgumentCaptor.forClass(FeeRecord.class);
        verify(recordMapper, times(3)).insert(captor.capture());
        List<FeeRecord> saved = captor.getAllValues();
        BigDecimal sum = saved.stream().map(FeeRecord::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add);
        assertEquals(0, new BigDecimal("100.00").compareTo(sum), "分摊合计必须等于总额，实际=" + sum);
        assertEquals(new BigDecimal("33.34"), saved.get(0).getAmount());
        assertEquals(new BigDecimal("33.33"), saved.get(2).getAmount());
        assertEquals("周三晚场 2027-03-10", saved.get(0).getTitle());
        assertEquals(FeeRecord.CATEGORY_GAME, saved.get(0).getCategory());
    }

    @Test
    @DisplayName("AA 分摊：没报名的人不参与；已分摊过的球局拒绝重复生成")
    void rejectsEmptyAndDuplicateSplit() {
        when(gameMapper.selectById(5L)).thenReturn(new Game());
        when(registrationMapper.selectList(any())).thenReturn(List.of());
        BizException empty = assertThrows(BizException.class,
                () -> service.splitGame(9L, 5L, new BigDecimal("50"), null));
        assertTrue(empty.getMessage().contains("还没有报名"));

        when(registrationMapper.selectList(any())).thenReturn(List.of(reg(1L)));
        when(recordMapper.selectCount(any())).thenReturn(2L);
        BizException dup = assertThrows(BizException.class,
                () -> service.splitGame(9L, 5L, new BigDecimal("50"), null));
        assertTrue(dup.getMessage().contains("已生成"));
        verify(recordMapper, never()).insert(any(FeeRecord.class));
    }

    @Test
    @DisplayName("收款：未缴 → 已缴，记录方式、时间与操作人")
    void confirmsPayment() {
        FeeRecord record = new FeeRecord();
        record.setId(3L);
        record.setUserId(1L);
        record.setAmount(new BigDecimal("60.00"));
        record.setStatus(FeeRecord.STATUS_UNPAID);
        when(recordMapper.selectById(3L)).thenReturn(record);
        when(userMapper.selectBatchIds(any())).thenReturn(List.of(user(1L, "张三")));

        FeeRecordView view = service.pay(9L, 3L, "现金", null);

        assertEquals(FeeRecord.STATUS_PAID, view.status());
        assertEquals("现金", view.paidMethod());
        assertEquals("张三", view.userName());
        assertNotNull(view.paidTime());
        verify(recordMapper).updateById(record);
    }

    @Test
    @DisplayName("收款：已收过的账单不允许重复确认")
    void rejectsDoublePay() {
        FeeRecord record = new FeeRecord();
        record.setId(3L);
        record.setStatus(FeeRecord.STATUS_PAID);
        when(recordMapper.selectById(3L)).thenReturn(record);

        BizException e = assertThrows(BizException.class, () -> service.pay(9L, 3L, "转账", null));
        assertTrue(e.getMessage().contains("已经确认收款"));
    }

    @Test
    @DisplayName("权限：无 fee:manage 时管理接口一律 403")
    void requiresFeePermission() {
        doThrow(new BizException(ErrorCode.FORBIDDEN, "缺少权限：fee:manage"))
                .when(permissionService).requirePermission(5L, PermissionService.P_FEE_MANAGE);

        assertThrows(BizException.class, () -> service.summary(5L));
        assertThrows(BizException.class, () -> service.records(5L, null, null, null));
        assertThrows(BizException.class, () -> service.plans(5L));
    }

    @Test
    @DisplayName("删除方案：已有账单时拒绝，提示改用停用")
    void refusesDeletingPlanWithBills() {
        when(planMapper.selectById(1L)).thenReturn(plan());
        when(recordMapper.selectCount(any())).thenReturn(3L);

        BizException e = assertThrows(BizException.class, () -> service.deletePlan(9L, 1L));
        assertTrue(e.getMessage().contains("停用"));
        verify(planMapper, never()).deleteById(1L);
    }

    @Test
    @DisplayName("方案校验：结束日期早于开始日期直接拒绝")
    void rejectsBadPeriod() {
        FeePlanRequest req = new FeePlanRequest();
        req.setName("春季会费");
        req.setAmount(new BigDecimal("60"));
        req.setPeriodStart(LocalDate.of(2027, 7, 1));
        req.setPeriodEnd(LocalDate.of(2027, 3, 1));

        BizException e = assertThrows(BizException.class, () -> service.createPlan(9L, req));
        assertTrue(e.getMessage().contains("周期"));
    }
}
