package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.FeePlanRequest;
import com.yuyue.dto.FeePlanView;
import com.yuyue.dto.FeeRecordView;
import com.yuyue.dto.FeeSummary;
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
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.HashMap;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;

/**
 * 俱乐部账本：会费与球局 AA 分摊。
 * <p>
 * 三条原则：
 * <ul>
 *   <li><b>只有应收与已收，不碰资金</b>：钱走线下转账/现金，系统记录「谁该交、谁交了、谁确认的」；</li>
 *   <li><b>账单是快照</b>：方案改名、球局改标题都不改历史账单；</li>
 *   <li><b>不重复计费</b>：同一人同一方案/同一球局只有一张账单，由唯一键兜底。</li>
 * </ul>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class FeeService {

    /** 管理端账单列表上限：社团量级（百人 × 几期）足够，避免一次拉全表 */
    private static final int LIST_LIMIT = 500;

    private final FeePlanMapper planMapper;
    private final FeeRecordMapper recordMapper;
    private final UserMapper userMapper;
    private final GameMapper gameMapper;
    private final RegistrationMapper registrationMapper;
    private final PermissionService permissionService;

    /* ==================== 会费方案 ==================== */

    /** 方案列表（含收缴进度） */
    public List<FeePlanView> plans(Long operatorId) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        List<FeePlan> plans = planMapper.selectList(new LambdaQueryWrapper<FeePlan>()
                .orderByDesc(FeePlan::getPeriodStart)
                .orderByDesc(FeePlan::getId));
        if (plans.isEmpty()) {
            return List.of();
        }
        List<Long> ids = plans.stream().map(FeePlan::getId).toList();
        List<FeeRecord> records = recordMapper.selectList(new LambdaQueryWrapper<FeeRecord>()
                .eq(FeeRecord::getCategory, FeeRecord.CATEGORY_DUES)
                .in(FeeRecord::getPlanId, ids));

        Map<Long, List<FeeRecord>> byPlan = new HashMap<>();
        for (FeeRecord r : records) {
            byPlan.computeIfAbsent(r.getPlanId(), k -> new ArrayList<>()).add(r);
        }
        return plans.stream().map(p -> toPlanView(p, byPlan.getOrDefault(p.getId(), List.of()))).toList();
    }

    @Transactional
    public FeePlanView createPlan(Long operatorId, FeePlanRequest req) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        checkPeriod(req);
        checkNameUnique(null, req.getName());
        FeePlan plan = new FeePlan();
        applyPlan(plan, req);
        plan.setEnabled(req.getEnabled() == null ? 1 : req.getEnabled());
        plan.setDeleted(0);
        planMapper.insert(plan);
        return toPlanView(plan, List.of());
    }

    @Transactional
    public FeePlanView updatePlan(Long operatorId, Long planId, FeePlanRequest req) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        FeePlan plan = planMapper.selectById(planId);
        if (plan == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "会费方案不存在");
        }
        checkPeriod(req);
        checkNameUnique(planId, req.getName());
        applyPlan(plan, req);
        if (req.getEnabled() != null) {
            plan.setEnabled(req.getEnabled());
        }
        planMapper.updateById(plan);
        return toPlanView(plan, List.of());
    }

    /** 删除方案：已生成账单时拒绝（账单要留着对账），只能停用 */
    @Transactional
    public void deletePlan(Long operatorId, Long planId) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        FeePlan plan = planMapper.selectById(planId);
        if (plan == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "会费方案不存在");
        }
        long bills = recordMapper.selectCount(new LambdaQueryWrapper<FeeRecord>()
                .eq(FeeRecord::getPlanId, planId));
        if (bills > 0) {
            throw new BizException(ErrorCode.PARAM_ERROR,
                    "该方案已生成 " + bills + " 张账单，删除会让账单失去依据，请改为「停用」");
        }
        planMapper.deleteById(planId);
    }

    /**
     * 为在册会员批量生成会费账单。
     * <p>
     * 口径：优先「已通过 SHUKE 认证」的会员；俱乐部还没用认证时退回全部用户，
     * 否则新系统一条账单都生成不了。已生成过的自动跳过，重复点不会重复收费。
     */
    @Transactional
    public BillRun generateBills(Long operatorId, Long planId) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        FeePlan plan = planMapper.selectById(planId);
        if (plan == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "会费方案不存在");
        }
        if (plan.getEnabled() == null || plan.getEnabled() != 1) {
            throw new BizException(ErrorCode.PARAM_ERROR, "该方案已停用，不能生成账单");
        }

        List<User> verified = userMapper.selectList(new LambdaQueryWrapper<User>()
                .eq(User::getIsVerified, 1));
        boolean fallback = verified.isEmpty();
        List<User> targets = fallback
                ? userMapper.selectList(new LambdaQueryWrapper<User>())
                : verified;
        if (targets.isEmpty()) {
            throw new BizException(ErrorCode.PARAM_ERROR, "还没有可生成账单的会员");
        }

        Set<Long> existed = new HashSet<>();
        for (FeeRecord r : recordMapper.selectList(new LambdaQueryWrapper<FeeRecord>()
                .eq(FeeRecord::getPlanId, planId))) {
            existed.add(r.getUserId());
        }

        int created = 0;
        for (User u : targets) {
            if (existed.contains(u.getId())) {
                continue;
            }
            FeeRecord r = new FeeRecord();
            r.setUserId(u.getId());
            r.setCategory(FeeRecord.CATEGORY_DUES);
            r.setPlanId(planId);
            r.setTitle(plan.getName());
            r.setAmount(plan.getAmount());
            r.setStatus(FeeRecord.STATUS_UNPAID);
            r.setDeleted(0);
            recordMapper.insert(r);
            created++;
        }
        log.info("会费账单生成 planId={} operator={} created={} total={} fallbackAllMembers={}",
                planId, operatorId, created, targets.size(), fallback);
        return new BillRun(created, targets.size() - created, targets.size(), fallback);
    }

    /* ==================== 账单 ==================== */

    /** 管理端账单 / 欠费名单 */
    public List<FeeRecordView> records(Long operatorId, Integer status, String category, String keyword) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        List<FeeRecord> rows = recordMapper.selectList(new LambdaQueryWrapper<FeeRecord>()
                .eq(status != null, FeeRecord::getStatus, status)
                .eq(category != null && !category.isBlank(), FeeRecord::getCategory, category)
                .like(keyword != null && !keyword.isBlank(), FeeRecord::getTitle, keyword)
                .orderByAsc(FeeRecord::getStatus)
                .orderByDesc(FeeRecord::getCreateTime)
                .last("limit " + LIST_LIMIT));
        Map<Long, String> names = userNames(rows.stream().map(FeeRecord::getUserId).toList());
        return rows.stream()
                .map(r -> toView(r, names.get(r.getUserId()), r.getUserId().equals(operatorId)))
                .toList();
    }

    /** 我的账单：未缴在前，其次按时间倒序 */
    public List<FeeRecordView> mine(Long userId) {
        List<FeeRecord> rows = recordMapper.selectList(new LambdaQueryWrapper<FeeRecord>()
                .eq(FeeRecord::getUserId, userId)
                .orderByAsc(FeeRecord::getStatus)
                .orderByDesc(FeeRecord::getCreateTime)
                .last("limit " + LIST_LIMIT));
        return rows.stream().map(r -> toView(r, null, true)).toList();
    }

    /** 确认收款 */
    @Transactional
    public FeeRecordView pay(Long operatorId, Long recordId, String method, String remark) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        FeeRecord record = recordMapper.selectById(recordId);
        if (record == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "账单不存在");
        }
        if (record.getStatus() != null && record.getStatus() == FeeRecord.STATUS_PAID) {
            throw new BizException(ErrorCode.PARAM_ERROR, "这张账单已经确认收款了");
        }
        record.setStatus(FeeRecord.STATUS_PAID);
        record.setPaidMethod(method == null || method.isBlank() ? "转账" : method.trim());
        record.setPaidTime(LocalDateTime.now());
        record.setOperatorId(operatorId);
        if (remark != null && !remark.isBlank()) {
            record.setRemark(remark.trim());
        }
        recordMapper.updateById(record);
        log.info("收款确认 recordId={} user={} operator={} amount={}",
                recordId, record.getUserId(), operatorId, record.getAmount());
        return toView(record, userNames(List.of(record.getUserId())).get(record.getUserId()),
                record.getUserId().equals(operatorId));
    }

    /** 撤销收款：记错了要能改回来，但不能直接删除账单（留痕） */
    @Transactional
    public void unpay(Long operatorId, Long recordId) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        FeeRecord record = recordMapper.selectById(recordId);
        if (record == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "账单不存在");
        }
        if (record.getStatus() == null || record.getStatus() != FeeRecord.STATUS_PAID) {
            throw new BizException(ErrorCode.PARAM_ERROR, "这张账单还没收款");
        }
        record.setStatus(FeeRecord.STATUS_UNPAID);
        record.setPaidMethod(null);
        record.setPaidTime(null);
        record.setOperatorId(null);
        recordMapper.updateById(record);
        log.info("收款撤销 recordId={} operator={}", recordId, operatorId);
    }

    /** 作废账单（例如重复生成、人员退出）：软删除，不再计入欠费 */
    @Transactional
    public void voidRecord(Long operatorId, Long recordId) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        FeeRecord record = recordMapper.selectById(recordId);
        if (record == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "账单不存在");
        }
        recordMapper.deleteById(recordId);
        log.info("账单作废 recordId={} operator={}", recordId, operatorId);
    }

    /* ==================== 球局 AA 分摊 ==================== */

    /**
     * 按球局生成分摊账单：总额按报名人数均摊到分，除不尽的零头按顺序补给前几位。
     * <p>
     * 用「分」为单位做整数分配，避免 100/3 这类除法出现「三个人各 33.33，最后差一分」的问题。
     */
    @Transactional
    public BillRun splitGame(Long operatorId, Long gameId, BigDecimal totalAmount, String remark) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        Game game = gameMapper.selectById(gameId);
        if (game == null) {
            throw new BizException(ErrorCode.PARAM_ERROR, "球局不存在");
        }
        List<Registration> regs = registrationMapper.selectList(new LambdaQueryWrapper<Registration>()
                .eq(Registration::getGameId, gameId));
        if (regs.isEmpty()) {
            throw new BizException(ErrorCode.PARAM_ERROR, "该球局还没有报名，无法分摊");
        }
        long existed = recordMapper.selectCount(new LambdaQueryWrapper<FeeRecord>()
                .eq(FeeRecord::getGameId, gameId));
        if (existed > 0) {
            throw new BizException(ErrorCode.PARAM_ERROR, "该球局已生成过分摊账单，如需重算请先作废原账单");
        }

        List<Long> userIds = regs.stream().map(Registration::getUserId).distinct().toList();
        long cents = totalAmount.movePointRight(2).setScale(0, RoundingMode.HALF_UP).longValueExact();
        long base = cents / userIds.size();
        long remainder = cents % userIds.size();

        String title = game.getTitle() + (game.getPlayDate() == null ? "" : " " + game.getPlayDate());
        if (title.length() > 64) {
            title = title.substring(0, 64);
        }
        int created = 0;
        for (int i = 0; i < userIds.size(); i++) {
            long share = base + (i < remainder ? 1 : 0);
            FeeRecord r = new FeeRecord();
            r.setUserId(userIds.get(i));
            r.setCategory(FeeRecord.CATEGORY_GAME);
            r.setGameId(gameId);
            r.setTitle(title);
            r.setAmount(BigDecimal.valueOf(share, 2));
            r.setStatus(FeeRecord.STATUS_UNPAID);
            r.setRemark(remark == null || remark.isBlank() ? null : remark.trim());
            r.setDeleted(0);
            recordMapper.insert(r);
            created++;
        }
        log.info("球局分摊生成 gameId={} total={} people={} operator={}",
                gameId, totalAmount, created, operatorId);
        return new BillRun(created, 0, created, false);
    }

    /* ==================== 概览 ==================== */

    /** 财务概览（管理端）：应收、已收、欠费人数与欠费前五 */
    public FeeSummary summary(Long operatorId) {
        permissionService.requirePermission(operatorId, PermissionService.P_FEE_MANAGE);
        List<FeeRecord> all = recordMapper.selectList(new LambdaQueryWrapper<FeeRecord>()
                .select(FeeRecord::getId, FeeRecord::getUserId, FeeRecord::getAmount,
                        FeeRecord::getStatus, FeeRecord::getCategory));

        BigDecimal unpaid = BigDecimal.ZERO;
        BigDecimal paid = BigDecimal.ZERO;
        long unpaidCount = 0;
        long paidCount = 0;
        Map<Long, long[]> perPersonCount = new LinkedHashMap<>();
        Map<Long, BigDecimal> perPersonAmount = new LinkedHashMap<>();
        for (FeeRecord r : all) {
            if (r.getStatus() != null && r.getStatus() == FeeRecord.STATUS_PAID) {
                paid = paid.add(r.getAmount());
                paidCount++;
            } else {
                unpaid = unpaid.add(r.getAmount());
                unpaidCount++;
                perPersonCount.computeIfAbsent(r.getUserId(), k -> new long[]{0})[0]++;
                perPersonAmount.merge(r.getUserId(), r.getAmount(), BigDecimal::add);
            }
        }
        List<Long> topDebtors = perPersonAmount.entrySet().stream()
                .sorted(Map.Entry.<Long, BigDecimal>comparingByValue().reversed())
                .limit(5)
                .map(Map.Entry::getKey)
                .toList();
        Map<Long, String> debtorNames = userNames(topDebtors);
        List<FeeSummary.Debtor> debtors = topDebtors.stream()
                .map(id -> new FeeSummary.Debtor(id, debtorNames.get(id),
                        perPersonCount.getOrDefault(id, new long[]{0})[0],
                        perPersonAmount.get(id)))
                .toList();

        long members = userMapper.selectCount(new LambdaQueryWrapper<User>().eq(User::getIsVerified, 1));
        return new FeeSummary(unpaid, paid, unpaidCount, paidCount, members, debtors);
    }

    /* ==================== 内部 ==================== */

    /** 一次批量生成的结果：新生成几张、跳过几张、覆盖多少人 */
    public record BillRun(int created, int skipped, int total, boolean fallbackAllMembers) {
    }

    private FeePlanView toPlanView(FeePlan p, List<FeeRecord> records) {
        long paidCount = records.stream()
                .filter(r -> r.getStatus() != null && r.getStatus() == FeeRecord.STATUS_PAID).count();
        BigDecimal paidAmount = records.stream()
                .filter(r -> r.getStatus() != null && r.getStatus() == FeeRecord.STATUS_PAID)
                .map(FeeRecord::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add);
        BigDecimal unpaidAmount = records.stream()
                .filter(r -> r.getStatus() == null || r.getStatus() != FeeRecord.STATUS_PAID)
                .map(FeeRecord::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add);
        return new FeePlanView(p.getId(), p.getName(), p.getAmount(), p.getPeriodStart(), p.getPeriodEnd(),
                p.getRemark(), p.getEnabled(), records.size(), paidCount, records.size() - paidCount,
                paidAmount, unpaidAmount);
    }

    private void applyPlan(FeePlan plan, FeePlanRequest req) {
        plan.setName(req.getName().trim());
        plan.setAmount(req.getAmount().setScale(2, RoundingMode.HALF_UP));
        plan.setPeriodStart(req.getPeriodStart());
        plan.setPeriodEnd(req.getPeriodEnd());
        plan.setRemark(req.getRemark() == null || req.getRemark().isBlank() ? null : req.getRemark().trim());
    }

    private void checkPeriod(FeePlanRequest req) {
        if (req.getPeriodEnd().isBefore(req.getPeriodStart())) {
            throw new BizException(ErrorCode.PARAM_ERROR, "周期结束日期不能早于开始日期");
        }
    }

    /** 同名方案会让人对不上账，给个明确提示而不是靠唯一键报 500 */
    private void checkNameUnique(Long excludeId, String name) {
        FeePlan exist = planMapper.selectOne(new LambdaQueryWrapper<FeePlan>()
                .eq(FeePlan::getName, name.trim())
                .last("limit 1"));
        if (exist != null && !exist.getId().equals(excludeId)) {
            throw new BizException(ErrorCode.PARAM_ERROR, "已存在同名会费方案：" + name);
        }
    }

    private FeeRecordView toView(FeeRecord r, String userName, boolean mine) {
        return new FeeRecordView(r.getId(), r.getUserId(), userName, r.getCategory(),
                r.getPlanId(), r.getGameId(), r.getTitle(), r.getAmount(), r.getStatus(),
                r.getPaidMethod(), r.getPaidTime(), r.getRemark(), r.getCreateTime(), mine);
    }

    private Map<Long, String> userNames(List<Long> userIds) {
        Set<Long> ids = new HashSet<>(userIds);
        Map<Long, String> map = new HashMap<>();
        if (ids.isEmpty()) {
            return map;
        }
        for (User u : userMapper.selectBatchIds(ids)) {
            String name = u.getNickname() == null || u.getNickname().isBlank() ? u.getName() : u.getNickname();
            map.put(u.getId(), name == null || name.isBlank() ? "会员" + u.getId() : name);
        }
        return map;
    }

    /** 供其他模块展示人民币金额时统一保留两位小数 */
    public static BigDecimal money(BigDecimal value) {
        return value == null ? BigDecimal.ZERO : value.setScale(2, RoundingMode.HALF_UP);
    }

    /** 排序辅助：未缴在前 */
    static Comparator<FeeRecord> unpaidFirst() {
        return Comparator.comparingInt(r -> r.getStatus() == null ? 0 : r.getStatus());
    }

    /** 供测试与页面提示用：今天之后是否还有效 */
    static boolean isEffective(FeePlan plan) {
        return plan.getEnabled() != null && plan.getEnabled() == 1
                && plan.getPeriodEnd() != null && !plan.getPeriodEnd().isBefore(LocalDate.now());
    }
}
