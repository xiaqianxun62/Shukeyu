package com.yuyue.dto;

import java.math.BigDecimal;
import java.time.LocalDate;

/**
 * 会费方案列表项：方案本身 + 已生成账单的收缴情况。
 *
 * @param unpaidCount  未缴人数
 * @param unpaidAmount 未缴合计（应收未收）
 */
public record FeePlanView(
        Long id,
        String name,
        BigDecimal amount,
        LocalDate periodStart,
        LocalDate periodEnd,
        String remark,
        Integer enabled,
        long totalCount,
        long paidCount,
        long unpaidCount,
        BigDecimal paidAmount,
        BigDecimal unpaidAmount) {
}
