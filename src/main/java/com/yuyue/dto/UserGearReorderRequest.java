package com.yuyue.dto;

import jakarta.validation.constraints.NotEmpty;
import lombok.Data;

import java.util.List;

/** 我的装备墙：同一分类内的排序调整（传完整有序 ID 列表） */
@Data
public class UserGearReorderRequest {

    @NotEmpty(message = "排序 ID 列表不能为空")
    private List<Long> ids;
}
