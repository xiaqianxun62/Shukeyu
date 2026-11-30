package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

/** ELO 分布自定义分段 */
@Data
@TableName("elo_bucket")
public class EloBucket {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 展示标签 */
    private String label;

    /** 下限（含），null = 无下限 */
    private Integer minRating;

    /** 上限（含），null = 无上限；min=max 即精确值 */
    private Integer maxRating;

    private Integer sort;

    @TableLogic
    private Integer deleted;
}
