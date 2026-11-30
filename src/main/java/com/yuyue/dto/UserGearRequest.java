package com.yuyue.dto;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import lombok.Data;

/** 新增/编辑「我的装备墙」条目 */
@Data
public class UserGearRequest {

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

    @Size(max = 2000)
    private String description;

    @Size(max = 32)
    private String price;

    @Size(max = 255)
    private String link;

    /** 图片 URL，换行分隔；空串表示清空 */
    private String photos;

    /** library=从装备库选择 / custom=自定义上传，空默认 custom */
    @Size(max = 16)
    private String source;

    /** 来源装备库条目 ID */
    private Long sourceGearId;

    private Integer sort;
}
