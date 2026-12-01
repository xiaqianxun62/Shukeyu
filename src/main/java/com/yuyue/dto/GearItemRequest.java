package com.yuyue.dto;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import lombok.Data;

/** 新增/编辑装备展示条目 */
@Data
public class GearItemRequest {

    @NotBlank(message = "分类不能为空")
    @Size(max = 32, message = "分类不能超过 32 字")
    private String category;

    @NotBlank(message = "装备名称不能为空")
    @Size(max = 100, message = "装备名称不能超过 100 字")
    private String name;

    @Size(max = 64)
    private String brand;

    @Size(max = 100)
    private String model;

    /** 商品代码（官方货号），批量导入时的去重键 */
    @Size(max = 32, message = "商品代码不能超过 32 字")
    private String skuCode;

    /** 系列，如「天斧系列」 */
    @Size(max = 32)
    private String series;

    /** 产地，如「日本制造」 */
    @Size(max = 32)
    private String originPlace;

    @Size(max = 2000)
    private String description;

    @Size(max = 32)
    private String price;

    @Size(max = 255)
    private String link;

    /** 图片 URL，换行分隔；空串表示清空 */
    private String photos;

    private Integer sort;

    /** 便当盒卡片尺寸：1x1 / 2x1 / 2x2 */
    @Size(max = 8)
    private String tileSize;

    private Integer enabled;
}
