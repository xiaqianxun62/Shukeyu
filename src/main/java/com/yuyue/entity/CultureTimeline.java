package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDate;
import java.time.LocalDateTime;

/** 俱乐部文化时间线条目（标题与图片同属一条记录，官网首页按时间轴展示） */
@Data
@TableName("culture_timeline")
public class CultureTimeline {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 事件日期 */
    private LocalDate eventDate;

    /** 事件标题 */
    private String title;

    /** 事件描述 */
    private String description;

    /** 标签（里程碑 / 赛事 / 日常等） */
    private String tag;

    /** 图片 URL，换行分隔 */
    private String photos;

    /** 创建/最后编辑人 */
    private Long createdBy;

    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;

    private LocalDateTime updateTime;
}
