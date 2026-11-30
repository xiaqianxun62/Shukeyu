package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDateTime;

/** 俱乐部文化基础配置（单行，id 固定为 1） */
@Data
@TableName("culture_info")
public class CultureInfo {

    @TableId(type = IdType.INPUT)
    private Long id;

    /** 1=官网首页展示 */
    private Integer enabled;

    private String title;

    private String slogan;

    /** 俱乐部介绍（多行） */
    private String intro;

    /** 核心价值观（每行一条）：字段名避开 SQL 保留字 values，映射 core_values 列 */
    private String coreValues;

    /** 活动照片 URL，换行分隔 */
    private String photos;

    private LocalDateTime createTime;

    private LocalDateTime updateTime;

    public static final Long SINGLETON_ID = 1L;
}
