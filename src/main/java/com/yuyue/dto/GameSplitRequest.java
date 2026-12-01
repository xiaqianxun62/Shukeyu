package com.yuyue.dto;

import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.math.BigDecimal;

/** 按球局生成 AA 分摊账单：送本场总额，人均由后端按报名人数算 */
@Data
public class GameSplitRequest {

    @NotNull(message = "请填写本场总费用")
    @DecimalMin(value = "0.01", message = "总费用必须大于 0")
    private BigDecimal totalAmount;

    @Size(max = 100, message = "备注最多 100 字")
    private String remark;
}
