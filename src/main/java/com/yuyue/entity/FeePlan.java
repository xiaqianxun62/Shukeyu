package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalDateTime;

/**
 * 会费方案：一期会费多少钱、覆盖哪段时间。
 * <p>
 * 方案只是「模板」，真正的应收落在 {@link FeeRecord}：改方案金额不会追溯已生成的账单。
 */
@Data
@TableName("fee_plan")
public class FeePlan {

    @TableId(type = IdType.AUTO)
    private Long id;

    private String name;

    /** 每人应缴金额（元） */
    private BigDecimal amount;

    private LocalDate periodStart;

    private LocalDate periodEnd;

    private String remark;

    /** 1 启用（可生成账单） 0 停用 */
    private Integer enabled;

    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;

    private LocalDateTime updateTime;
}
