package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.fasterxml.jackson.annotation.JsonFormat;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.time.LocalTime;

/**
 * 球场场地字典（球局发布时下拉选择）
 */
@Data
@TableName("court")
public class Court {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 球场名称（唯一） */
    private String name;

    /** 详细地址（可选） */
    private String address;

    /** 纬度（可选） */
    private BigDecimal lat;

    /** 经度（可选） */
    private BigDecimal lng;

    /** 排序，数字越小越靠前 */
    private Integer sort;

    /** 1 启用 0 停用 */
    private Integer enabled;

    /** 开放开始时间（预定时段的起点，如 08:00） */
    @JsonFormat(pattern = "HH:mm")
    private LocalTime openTime;

    /** 开放结束时间（最后一个时段必须在此之前结束，如 22:00） */
    @JsonFormat(pattern = "HH:mm")
    private LocalTime closeTime;

    /** 每个预定段的时长（分钟），60 即整点开约 */
    private Integer slotMinutes;

    /** 是否开放线上预定：0 否（只作为球局场地使用） 1 是 */
    private Integer bookingEnabled;

    /** 可提前预定几天（今天起算） */
    private Integer bookingDaysAhead;

    /** 逻辑删除标记：0 正常 1 已删除 */
    @TableLogic
    private Integer deleteFlag;

    private LocalDateTime createTime;

    private LocalDateTime updateTime;
}
