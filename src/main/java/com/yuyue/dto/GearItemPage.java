package com.yuyue.dto;

import com.yuyue.entity.GearItem;
import lombok.Data;

import java.util.List;

/**
 * 装备库分页结果。
 *
 * <p>装备库一次导入就是几百条（YONEX 目录 745 条），官网 / 小程序一屏只能放
 * 4 列 × 3 行，所以列表改成按页取：{@code total} 用来画页码，
 * {@code hasMore} 给「加载更多」式的滚动列表用，两者不必都算。
 */
@Data
public class GearItemPage {

    /** 当前页条目 */
    private List<GearItem> items;

    /** 全部在架分类及数量（分类标签用，不随分页变化） */
    private List<GearCategoryCount> categories;

    /** 符合条件的总数（不受分页影响） */
    private long total;

    /** 当前页码，从 1 开始 */
    private int page;

    /** 每页条数 */
    private int pageSize;

    /** 总页数（total=0 时为 0） */
    private int pages;

    /** 是否还有下一页 */
    private boolean hasMore;

    public static GearItemPage of(List<GearItem> items, long total, int page, int pageSize) {
        GearItemPage result = new GearItemPage();
        result.setItems(items);
        result.setTotal(total);
        result.setPage(page);
        result.setPageSize(pageSize);
        result.setPages((int) ((total + pageSize - 1) / pageSize));
        result.setHasMore((long) page * pageSize < total);
        return result;
    }
}
