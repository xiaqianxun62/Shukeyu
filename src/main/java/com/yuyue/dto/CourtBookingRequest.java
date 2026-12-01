package com.yuyue.dto;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.time.LocalDate;

/**
 * 预定一个球场时段。
 * <p>
 * 只送「哪天、哪片场、从几点开始」：结束时间由场地的 slot_minutes 推算，
 * 避免前端自己算时长、和后台配置对不上。
 */
@Data
public class CourtBookingRequest {

    @NotNull(message = "请选择球场")
    private Long courtId;

    @NotNull(message = "请选择日期")
    private LocalDate bookingDate;

    /** 时段起点，格式 HH:mm，必须落在场地开放时段的分割点上 */
    @NotBlank(message = "请选择时段")
    @Pattern(regexp = "^([01]\\d|2[0-3]):[0-5]\\d$", message = "时段格式应为 HH:mm")
    private String startTime;

    @Size(max = 32, message = "联系方式最多 32 字")
    private String contact;

    @Size(max = 100, message = "备注最多 100 字")
    private String remark;
}
