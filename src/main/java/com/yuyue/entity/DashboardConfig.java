package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDateTime;

/** 首页数据看板显示配置（单行，id 固定为 1） */
@Data
@TableName("dashboard_config")
public class DashboardConfig {

    @TableId(type = IdType.INPUT)
    private Long id;

    private Integer showUsers;
    private Integer showGames;
    private Integer showMatches;
    private Integer showRegistrations;
    private Integer showLast7;
    private Integer showRating;

    private LocalDateTime createTime;
    private LocalDateTime updateTime;

    public static final Long SINGLETON_ID = 1L;
}
