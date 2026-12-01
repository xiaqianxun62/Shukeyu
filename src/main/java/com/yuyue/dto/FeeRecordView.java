package com.yuyue.dto;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 一张账单（我的账单 / 管理端欠费名单通用）。
 *
 * @param userName 应缴人展示名；本人查看自己的账单时也无所谓暴露
 * @param mine     是否是当前登录用户的账单
 */
public record FeeRecordView(
        Long id,
        Long userId,
        String userName,
        String category,
        Long planId,
        Long gameId,
        String title,
        BigDecimal amount,
        Integer status,
        String paidMethod,
        LocalDateTime paidTime,
        String remark,
        LocalDateTime createTime,
        boolean mine) {
}
