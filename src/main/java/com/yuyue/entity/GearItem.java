package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDateTime;

/** 球友装备展示条目（球拍/球鞋/球线/手胶/球包等） */
@Data
@TableName("gear_item")
public class GearItem {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 分类：球拍/球鞋/球线/手胶/球包等 */
    private String category;

    private String name;
    private String brand;
    private String model;
    /** 商品代码（官方货号，如 AX100ZZYX）；批量导入按它去重 */
    private String skuCode;
    /** 系列（如「天斧系列」） */
    private String series;
    /** 产地（如「日本制造」） */
    private String originPlace;
    private String description;
    private String price;
    private String link;
    /** 图片 URL，换行分隔 */
    private String photos;

    private Integer sort;
    /** 便当盒卡片尺寸：1x1 / 2x1 / 2x2（2x2 为 main 锚点卡） */
    private String tileSize;
    private Integer enabled;
    private Long createdBy;

    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;
    private LocalDateTime updateTime;
}
