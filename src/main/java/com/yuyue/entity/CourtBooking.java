package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;

/**
 * 球场预定的一个时段占用。
 * <p>
 * 只存算好的起止时间，不存「第几个时段」：场地配置（开放时间、时段长度）日后调整时，
 * 历史预定仍然是当时约定的时间，不会跟着漂。
 */
@Data
@TableName("court_booking")
public class CourtBooking {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 球场 ID（court.id） */
    private Long courtId;

    /** 预定人 */
    private Long userId;

    private LocalDate bookingDate;

    private LocalTime startTime;

    private LocalTime endTime;

    /** 联系方式，便于临时协调 */
    private String contact;

    /** 备注：人数、用途等 */
    private String remark;

    /** 0 有效 1 已取消 */
    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;

    private LocalDateTime updateTime;
}
