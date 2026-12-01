package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.dto.FeePlanRequest;
import com.yuyue.dto.FeePlanView;
import com.yuyue.dto.FeeRecordView;
import com.yuyue.dto.FeeSummary;
import com.yuyue.dto.GameSplitRequest;
import com.yuyue.service.FeeService;
import com.yuyue.web.UserContext;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import java.util.List;

/**
 * 俱乐部账本：会费方案、账单收缴、球局 AA 分摊。
 * <p>
 * 权限：管理类接口统一 `fee:manage`（社长 / 系统管理员）；
 * 「我的账单」任何登录会员都能看，但只能看自己的。
 */
@Tag(name = "会费与分摊")
@RestController
@RequestMapping("/fees")
@RequiredArgsConstructor
public class FeeController {

    private final FeeService feeService;

    /* ---------- 会费方案 ---------- */

    @GetMapping("/plans")
    @Operation(summary = "会费方案列表（含收缴进度，需 fee:manage）")
    public ApiResponse<List<FeePlanView>> plans() {
        return ApiResponse.ok(feeService.plans(UserContext.require()));
    }

    @PostMapping("/plans")
    @Operation(summary = "新增会费方案")
    @OperationLog("新增会费方案")
    public ApiResponse<FeePlanView> createPlan(@RequestBody @Valid FeePlanRequest req) {
        return ApiResponse.ok(feeService.createPlan(UserContext.require(), req));
    }

    @PutMapping("/plans/{id}")
    @Operation(summary = "编辑会费方案（不影响已生成账单）")
    @OperationLog("编辑会费方案")
    public ApiResponse<FeePlanView> updatePlan(@PathVariable Long id, @RequestBody @Valid FeePlanRequest req) {
        return ApiResponse.ok(feeService.updatePlan(UserContext.require(), id, req));
    }

    @DeleteMapping("/plans/{id}")
    @Operation(summary = "删除会费方案（已生成账单时拒绝，请改用停用）")
    @OperationLog("删除会费方案")
    public ApiResponse<Void> deletePlan(@PathVariable Long id) {
        feeService.deletePlan(UserContext.require(), id);
        return ApiResponse.ok(null);
    }

    @PostMapping("/plans/{id}/bills")
    @Operation(summary = "按方案给在册会员批量生成账单（已生成过的跳过）")
    @OperationLog("生成会费账单")
    public ApiResponse<FeeService.BillRun> generateBills(@PathVariable Long id) {
        return ApiResponse.ok(feeService.generateBills(UserContext.require(), id));
    }

    /* ---------- 账单 ---------- */

    @GetMapping("/records")
    @Operation(summary = "账单 / 欠费名单（需 fee:manage）")
    public ApiResponse<List<FeeRecordView>> records(
            @RequestParam(required = false) Integer status,
            @RequestParam(required = false) String category,
            @RequestParam(required = false) String keyword) {
        return ApiResponse.ok(feeService.records(UserContext.require(), status, category, keyword));
    }

    @GetMapping("/mine")
    @Operation(summary = "我的账单（未缴在前）")
    public ApiResponse<List<FeeRecordView>> mine() {
        return ApiResponse.ok(feeService.mine(UserContext.require()));
    }

    @PutMapping("/records/{id}/pay")
    @Operation(summary = "确认收款")
    @OperationLog("确认收款")
    public ApiResponse<FeeRecordView> pay(
            @PathVariable Long id,
            @RequestParam(required = false) String method,
            @RequestParam(required = false) String remark) {
        return ApiResponse.ok(feeService.pay(UserContext.require(), id, method, remark));
    }

    @PutMapping("/records/{id}/unpay")
    @Operation(summary = "撤销收款（记错了改回来，账单保留）")
    @OperationLog("撤销收款")
    public ApiResponse<Void> unpay(@PathVariable Long id) {
        feeService.unpay(UserContext.require(), id);
        return ApiResponse.ok(null);
    }

    @DeleteMapping("/records/{id}")
    @Operation(summary = "作废账单（软删除，不再计入欠费）")
    @OperationLog("作废账单")
    public ApiResponse<Void> voidRecord(@PathVariable Long id) {
        feeService.voidRecord(UserContext.require(), id);
        return ApiResponse.ok(null);
    }

    /* ---------- 球局分摊与概览 ---------- */

    @PostMapping("/games/{gameId}/split")
    @Operation(summary = "按球局报名人数生成 AA 分摊账单")
    @OperationLog("生成球局分摊")
    public ApiResponse<FeeService.BillRun> splitGame(
            @PathVariable Long gameId, @RequestBody @Valid GameSplitRequest req) {
        return ApiResponse.ok(feeService.splitGame(
                UserContext.require(), gameId, req.getTotalAmount(), req.getRemark()));
    }

    @GetMapping("/summary")
    @Operation(summary = "财务概览：应收 / 已收 / 欠费前五（需 fee:manage）")
    public ApiResponse<FeeSummary> summary() {
        return ApiResponse.ok(feeService.summary(UserContext.require()));
    }
}
