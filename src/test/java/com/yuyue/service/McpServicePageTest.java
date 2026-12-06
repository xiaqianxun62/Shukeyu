package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.AbstractWrapper;
import com.baomidou.mybatisplus.core.conditions.SharedString;
import com.baomidou.mybatisplus.core.conditions.Wrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.McpMatchPage;
import com.yuyue.entity.McpMatch;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.McpMatchMapper;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;

import java.lang.reflect.Field;
import java.util.List;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.anyLong;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

/**
 * 赛事线索池分页：线索每天累积，管理页按页读。
 *
 * <p>只测「页码怎么换算成 LIMIT/OFFSET」和边界（越界、非法入参、空结果），SQL 本身交给数据库。
 */
@ExtendWith(MockitoExtension.class)
class McpServicePageTest {

    @Mock private McpMatchMapper mapper;
    @InjectMocks private McpService service;

    private McpMatch row(long id) {
        McpMatch match = new McpMatch();
        match.setId(id);
        match.setName("赛事" + id);
        return match;
    }

    @Test
    @DisplayName("默认每页 20 条，第 1 页不带偏移")
    void firstPageUsesDefaultSize() {
        when(mapper.selectCount(any())).thenReturn(45L);
        when(mapper.selectList(any())).thenReturn(List.of(row(2), row(1)));

        McpMatchPage page = service.page(null, null, null, null, 1, 0);

        assertEquals(20, page.getPageSize());
        assertEquals(45, page.getTotal());
        assertEquals(3, page.getPages());
        assertTrue(page.isHasMore());
        assertEquals(2, page.getItems().size());
        assertLimit("LIMIT 20 OFFSET 0");
    }

    @Test
    @DisplayName("第 3 页按每页 20 条偏移 40")
    void thirdPageSkipsTwoPages() {
        when(mapper.selectCount(any())).thenReturn(45L);
        when(mapper.selectList(any())).thenReturn(List.of(row(5)));

        McpMatchPage page = service.page("广州", "wechat", "upcoming", "online", 3, 20);

        assertEquals(3, page.getPage());
        assertFalse(page.isHasMore());
        assertLimit("LIMIT 20 OFFSET 40");
    }

    @Test
    @DisplayName("非法入参兜底：页码 0 当 1，每页超过 100 收敛到 100")
    void clampsIllegalArguments() {
        when(mapper.selectCount(any())).thenReturn(45L);
        when(mapper.selectList(any())).thenReturn(List.of());

        McpMatchPage page = service.page(null, null, "all", "all", 0, 9999);

        assertEquals(1, page.getPage());
        assertEquals(McpService.MAX_PAGE_SIZE, page.getPageSize());
        assertLimit("LIMIT 100 OFFSET 0");
    }

    @Test
    @DisplayName("未知 status 当 all 处理，不抛异常")
    void unknownStatusFallsBackToAll() {
        when(mapper.selectCount(any())).thenReturn(1L);
        when(mapper.selectList(any())).thenReturn(List.of(row(1)));

        McpMatchPage page = service.page(null, null, "whatever", "whatever", 1, 20);

        assertEquals(1, page.getTotal());
        assertEquals(1, page.getItems().size());
    }

    @Test
    @DisplayName("没有线索时不查明细，pages=0")
    void emptyResultSkipsListQuery() {
        when(mapper.selectCount(any())).thenReturn(0L);

        McpMatchPage page = service.page(null, null, "all", "pending", 1, 20);

        assertEquals(0, page.getTotal());
        assertEquals(0, page.getPages());
        assertFalse(page.isHasMore());
        verify(mapper, never()).selectList(any());
    }

    @Test
    @DisplayName("页码越界返回空列表，但仍带回 total/pages 让前端回退")
    void outOfRangePageReturnsEmptyItems() {
        when(mapper.selectCount(any())).thenReturn(45L);

        McpMatchPage page = service.page(null, "web", "past", "all", 9, 20);

        assertEquals(0, page.getItems().size());
        assertEquals(45, page.getTotal());
        assertEquals(3, page.getPages());
        assertFalse(page.isHasMore());
        verify(mapper, never()).selectList(any());
    }

    @Test
    @DisplayName("赛事广场默认每页 12 场，日期待定排最后")
    void publicPageUsesPlazaDefaultSize() {
        when(mapper.selectCount(any())).thenReturn(30L);
        when(mapper.selectList(any())).thenReturn(List.of(row(1)));

        McpMatchPage page = service.publicPage(null, 1, 0);

        assertEquals(McpService.DEFAULT_PUBLIC_PAGE_SIZE, page.getPageSize());
        assertEquals(3, page.getPages());
        assertTrue(page.isHasMore());
        assertLimit("ORDER BY start_date IS NULL, start_date ASC, id DESC LIMIT 12 OFFSET 0");
    }

    @Test
    @DisplayName("赛事广场第 2 页偏移一页")
    void publicPageSecondPage() {
        when(mapper.selectCount(any())).thenReturn(30L);
        when(mapper.selectList(any())).thenReturn(List.of(row(2)));

        service.publicPage("广州", 2, 12);

        assertLimit("LIMIT 12 OFFSET 12");
    }

    @Test
    @DisplayName("赛事广场没有可展示赛事时不查明细")
    void publicPageEmptySkipsListQuery() {
        when(mapper.selectCount(any())).thenReturn(0L);

        McpMatchPage page = service.publicPage(null, 1, 6);

        assertEquals(0, page.getTotal());
        assertEquals(0, page.getPages());
        verify(mapper, never()).selectList(any());
    }

    @Test
    @DisplayName("上架：只改状态字段，不把整行覆盖成空")
    void setPublishedTogglesFlag() {
        when(mapper.selectById(7L)).thenReturn(row(7));

        service.setPublished(7L, true);

        ArgumentCaptor<McpMatch> captor = ArgumentCaptor.forClass(McpMatch.class);
        verify(mapper).updateById(captor.capture());
        McpMatch update = captor.getValue();
        assertEquals(7L, update.getId());
        assertEquals(1, update.getPublished());
        assertEquals(null, update.getName());
        verify(mapper, never()).deleteById(anyLong());
    }

    @Test
    @DisplayName("上架不存在的线索：报 404")
    void setPublishedMissingThrowsNotFound() {
        when(mapper.selectById(404L)).thenReturn(null);

        BizException ex = assertThrows(BizException.class, () -> service.setPublished(404L, true));

        assertEquals(ErrorCode.NOT_FOUND.getCode(), ex.getCode());
        verify(mapper, never()).updateById(any(McpMatch.class));
    }

    @Test
    @DisplayName("删除线索：存在则逻辑删除")
    void deleteExistingRemovesRow() {
        when(mapper.selectById(7L)).thenReturn(row(7));

        service.delete(7L);

        verify(mapper).deleteById(7L);
    }

    @Test
    @DisplayName("删除不存在的线索：报 404 而不是静默成功")
    void deleteMissingThrowsNotFound() {
        when(mapper.selectById(99L)).thenReturn(null);

        BizException ex = assertThrows(BizException.class, () -> service.delete(99L));

        assertEquals(ErrorCode.NOT_FOUND.getCode(), ex.getCode());
        verify(mapper, never()).deleteById(99L);
    }

    /**
     * 读出明细查询的 lastSql 段，确认 LIMIT/OFFSET 真的拼进了语句。
     *
     * <p>LambdaQueryWrapper 渲染完整 SQL 要依赖 MyBatis-Plus 的列名缓存（需要 Spring 上下文），
     * 纯单测渲染不了；分页恰好全在 {@code last(String)} 这一段里，直接读字段就够。
     */
    @SuppressWarnings("unchecked")
    private void assertLimit(String expected) {
        ArgumentCaptor<Wrapper<McpMatch>> captor = ArgumentCaptor.forClass(Wrapper.class);
        verify(mapper).selectList(captor.capture());
        try {
            Field field = AbstractWrapper.class.getDeclaredField("lastSql");
            field.setAccessible(true);
            SharedString lastSql = (SharedString) field.get(captor.getValue());
            String actual = lastSql == null ? "" : lastSql.getStringValue();
            assertTrue(actual.contains(expected),
                    () -> "期望 SQL 含 [" + expected + "]，实际为 [" + actual + "]");
        } catch (ReflectiveOperationException e) {
            throw new IllegalStateException("读取 lastSql 失败", e);
        }
    }
}
