package com.yuyue.dto;

import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.math.BigDecimal;

/**
 * 球场场地新增 / 编辑请求（两者字段一致，复用一个 DTO）
 * <p>
 * 时间用 "HH:mm" 字符串而不是 LocalTime：管理端是原生 input[type=time]，
 * 直接回传它自己的格式最省事，解析与校验放在 Controller 一处完成。
 */
@Data
public class CourtRequest {

    @NotBlank(message = "球场名称不能为空")
    @Size(max = 64, message = "球场名称最多 64 字")
    private String name;

    @Size(max = 255, message = "地址最多 255 字")
    private String address;

    private BigDecimal lat;

    private BigDecimal lng;

    private Integer sort;

    private Integer enabled;

    /** 开放开始时间 HH:mm */
    @Pattern(regexp = "^([01]\\d|2[0-3]):[0-5]\\d$", message = "开放时间格式应为 HH:mm")
    private String openTime;

    /** 开放结束时间 HH:mm */
    @Pattern(regexp = "^([01]\\d|2[0-3]):[0-5]\\d$", message = "开放时间格式应为 HH:mm")
    private String closeTime;

    /** 每个时段时长（分钟） */
    @Min(value = 15, message = "时段时长最少 15 分钟")
    @Max(value = 240, message = "时段时长最多 240 分钟")
    private Integer slotMinutes;

    /** 1 开放线上预定 0 不开放 */
    private Integer bookingEnabled;

    /** 可提前预定天数 */
    @Min(value = 0, message = "提前天数不能为负")
    @Max(value = 30, message = "最多可提前 30 天")
    private Integer bookingDaysAhead;
}
