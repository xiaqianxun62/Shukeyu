package com.yuyue.dto;

import com.yuyue.entity.McpMatch;
import lombok.Data;

import java.util.List;

/**
 * MCP 赛事线索分页结果。
 *
 * <p>线索池是长期累积的（每天抓一轮，旧的也不删），一次全下会越来越慢，
 * 所以管理页按页取：{@code total} 画页码，{@code hasMore} 留给「加载更多」式的列表。
 */
@Data
public class McpMatchPage {

    /** 当前页线索，按入库时间倒序（最近抓到的先看） */
    private List<McpMatch> items;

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

    public static McpMatchPage of(List<McpMatch> items, long total, int page, int pageSize) {
        McpMatchPage result = new McpMatchPage();
        result.setItems(items);
        result.setTotal(total);
        result.setPage(page);
        result.setPageSize(pageSize);
        result.setPages((int) ((total + pageSize - 1) / pageSize));
        result.setHasMore((long) page * pageSize < total);
        return result;
    }
}
