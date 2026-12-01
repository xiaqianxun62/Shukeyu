package com.yuyue.dto;

import java.time.LocalDateTime;

/**
 * 一条球场预定（列表 / 详情通用）。
 *
 * @param userName   预定人展示名；非管理员看别人的预定时为 null（只暴露「已预定」这个事实）
 * @param mine       是否是当前登录用户自己订的
 * @param cancellable 当前登录用户能否取消（本人或持 court:manage，且时段尚未结束）
 */
public record CourtBookingView(
        Long id,
        Long courtId,
        String courtName,
        Long userId,
        String userName,
        String bookingDate,
        String startTime,
        String endTime,
        String contact,
        String remark,
        LocalDateTime createTime,
        boolean mine,
        boolean cancellable) {
}
