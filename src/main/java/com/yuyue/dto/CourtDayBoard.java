package com.yuyue.dto;

import java.util.List;

/**
 * 某一天的球场时段盘面：前端拿到它就能直接渲染「日期 → 场地 × 时段」的格子。
 * <p>
 * 为什么后端算好时段再下发：格子必须和预定校验用同一套规则（开放时间、时段长度），
 * 前端自己算一份迟早会和后台对不上，用户点了一个「看起来能订」的非法时段才报错。
 *
 * @param today        服务器当天日期，前端用来判断「今天」并禁用已过去的时段
 * @param bookingDates 可预定的日期列表（今天起，各场地 maxDaysAhead 取最大值）
 */
public record CourtDayBoard(String date, String today, List<String> bookingDates, List<CourtBoard> courts) {

    /**
     * 一片球场在某天的全部时段。
     *
     * @param bookingEnabled 该场地是否开放线上预定（关闭时前端整列置灰）
     * @param bookable       当前用户此刻能否在此场地预定（未登录、已满、非开放日都可能是 false）
     */
    public record CourtBoard(
            Long courtId,
            String courtName,
            String address,
            String openTime,
            String closeTime,
            int slotMinutes,
            boolean bookingEnabled,
            boolean bookable,
            int bookedCount,
            List<Slot> slots) {
    }

    /**
     * 单个时段。
     *
     * @param status FREE 空闲 / TAKEN 已被别人订 / MINE 自己订的 / PAST 已过去 / CLOSED 不开放
     * @param owner  预定人展示名，仅本人与管理员可见
     */
    public record Slot(
            String startTime,
            String endTime,
            String status,
            Long bookingId,
            String owner,
            String remark) {
    }
}
