package com.yuyue.dto;

import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDate;

/** 新增 / 编辑会费方案 */
@Data
public class FeePlanRequest {

    @NotBlank(message = "会费名称不能为空")
    @Size(max = 64, message = "会费名称最多 64 字")
    private String name;

    @NotNull(message = "请填写金额")
    @DecimalMin(value = "0.01", message = "金额必须大于 0")
    private BigDecimal amount;

    @NotNull(message = "请选择周期开始日期")
    private LocalDate periodStart;

    @NotNull(message = "请选择周期结束日期")
    private LocalDate periodEnd;

    @Size(max = 100, message = "说明最多 100 字")
    private String remark;

    /** 1 启用 0 停用；不传按启用处理 */
    private Integer enabled;
}
