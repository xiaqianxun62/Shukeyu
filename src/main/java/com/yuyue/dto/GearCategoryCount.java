package com.yuyue.dto;

import lombok.AllArgsConstructor;
import lombok.Data;

/**
 * 装备分类 + 该分类下在架条目数。
 *
 * <p>装备墙的分类标签必须一次给全：分页之后前端只拿得到当前页的 12 条，
 * 没法再从数据里推导「一共有哪些分类」。所以分类由后端按整表统计下发，
 * 跟着分页结果一起返回，前端切换标签时只需带 category 重新请求。
 */
@Data
@AllArgsConstructor
public class GearCategoryCount {

    private String category;

    private long count;
}
