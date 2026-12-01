package com.yuyue.dto;

import java.math.BigDecimal;
import java.util.List;

/**
 * 财务概览：应收、已收、欠费人数，以及按人的欠费排行（前几位）。
 *
 * @param unpaidAmount 尚未收到的合计
 * @param paidAmount   已确认收款的合计
 * @param unpaidCount  未缴账单数
 * @param paidCount    已缴账单数
 * @param memberCount  当前在册会员数（已认证）
 * @param debtors      欠费最多的人（管理端首页展示）
 */
public record FeeSummary(
        BigDecimal unpaidAmount,
        BigDecimal paidAmount,
        long unpaidCount,
        long paidCount,
        long memberCount,
        List<Debtor> debtors) {

    /** 单个欠费人：欠几笔、共多少 */
    public record Debtor(Long userId, String userName, long count, BigDecimal amount) {
    }
}
