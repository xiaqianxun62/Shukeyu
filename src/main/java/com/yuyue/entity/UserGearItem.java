package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDateTime;

/** 我的装备墙条目：登录用户按分类维护自己的装备网格 */
@Data
@TableName("user_gear_item")
public class UserGearItem {

    @TableId(type = IdType.AUTO)
    private Long id;

    private Long userId;

    /** 分类：球拍/球鞋/球线/手胶/球包等 */
    private String category;

    private String name;
    private String brand;
    private String model;
    private String description;
    private String price;
    private String link;
    /** 图片 URL，换行分隔 */
    private String photos;

    /** 来源：library=从装备库选择 / custom=自定义上传 */
    private String source;
    /** 来源装备库条目 ID */
    private Long sourceGearId;

    /** 同一分类内展示顺序 */
    private Integer sort;

    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;
    private LocalDateTime updateTime;
}
