package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 一张应收账单：会费（DUES）或球局分摊（GAME）。
 * <p>
 * 两类账单放同一张表，是为了「欠费名单一次查完」——按人汇总时不用跨表拼。
 * {@code title} 是建单时的快照：方案改名、球局改标题，都不该改动历史账单的说明。
 */
@Data
@TableName("fee_record")
public class FeeRecord {

    public static final String CATEGORY_DUES = "DUES";
    public static final String CATEGORY_GAME = "GAME";

    public static final int STATUS_UNPAID = 0;
    public static final int STATUS_PAID = 1;

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 应缴人 */
    private Long userId;

    /** DUES 会费 / GAME 球局分摊 */
    private String category;

    /** 会费方案 ID（GAME 时为空） */
    private Long planId;

    /** 球局 ID（DUES 时为空） */
    private Long gameId;

    /** 建单时的标题快照 */
    private String title;

    private BigDecimal amount;

    /** 0 未缴 1 已缴 */
    private Integer status;

    /** 收款方式：转账 / 现金 / 其他 */
    private String paidMethod;

    private LocalDateTime paidTime;

    /** 确认收款的操作人 */
    private Long operatorId;

    private String remark;

    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;

    private LocalDateTime updateTime;
}
