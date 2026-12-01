package com.yuyue.dto;

import com.yuyue.entity.Court;

import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;

/**
 * 管理端球场列表项：场地本身 + 引用计数 + 预定配置。
 * <p>
 * 为什么要带引用次数：球场是字典数据，被球局 / 赛事引用后就不该被删掉——
 * 删了之后 {@code courtMapper.selectById} 受逻辑删除影响查不到，历史球局会丢掉
 * 场地名与经纬度（地图定位直接失效）。管理端要能看到「还在被谁用」，
 * 删除按钮才有依据禁用。
 * <p>
 * 预定配置（开放时段 / 时段长度 / 提前天数）同样在此下发：管理端要在列表里
 * 一眼看出哪些场地没开预定、开的是几点到几点，而不是点进编辑框才知道。
 *
 * @param gameCount       引用该球场的球局数（不含已删除）
 * @param tournamentCount 引用该球场的赛事数（不含已删除）
 * @param bookingCount    今天起的有效预定数（含今天剩余时段）
 */
public record CourtAdminView(
        Long id,
        String name,
        String address,
        BigDecimal lat,
        BigDecimal lng,
        Integer sort,
        Integer enabled,
        String openTime,
        String closeTime,
        Integer slotMinutes,
        Integer bookingEnabled,
        Integer bookingDaysAhead,
        LocalDateTime createTime,
        LocalDateTime updateTime,
        long gameCount,
        long tournamentCount,
        long bookingCount) {

    private static final DateTimeFormatter HM = DateTimeFormatter.ofPattern("HH:mm");

    public static CourtAdminView of(Court c, long gameCount, long tournamentCount, long bookingCount) {
        return new CourtAdminView(
                c.getId(), c.getName(), c.getAddress(), c.getLat(), c.getLng(),
                c.getSort(), c.getEnabled(),
                c.getOpenTime() == null ? null : c.getOpenTime().format(HM),
                c.getCloseTime() == null ? null : c.getCloseTime().format(HM),
                c.getSlotMinutes(), c.getBookingEnabled(), c.getBookingDaysAhead(),
                c.getCreateTime(), c.getUpdateTime(),
                gameCount, tournamentCount, bookingCount);
    }

    /** 是否仍被业务数据引用（引用中的球场只能停用，不能删除） */
    public boolean inUse() {
        return gameCount > 0 || tournamentCount > 0;
    }
}
