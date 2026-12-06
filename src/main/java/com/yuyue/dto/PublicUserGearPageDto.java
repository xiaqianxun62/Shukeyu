package com.yuyue.dto;

import lombok.Builder;
import lombok.Data;

import java.util.List;

/** 首页球友装备墙分页结果 */
@Data
@Builder
public class PublicUserGearPageDto {
    private List<PublicUserGearDto> items;
    private int page;
    private int pageSize;
    private int total;
    private int pages;
}
