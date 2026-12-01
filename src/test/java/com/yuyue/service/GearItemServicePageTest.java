package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.AbstractWrapper;
import com.baomidou.mybatisplus.core.conditions.SharedString;
import com.baomidou.mybatisplus.core.conditions.Wrapper;
import com.yuyue.dto.GearItemPage;
import com.yuyue.entity.GearItem;
import com.yuyue.mapper.GearItemMapper;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;

import java.lang.reflect.Field;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

/**
 * 装备库分页：745 条不能一次全下，装备墙一屏 12 条（4 列 × 3 行）。
 *
 * <p>只测「页码怎么换算成 LIMIT/OFFSET」和边界（越界、非法入参），SQL 本身交给数据库。
 */
@ExtendWith(MockitoExtension.class)
class GearItemServicePageTest {

    @Mock private GearItemMapper mapper;
    @InjectMocks private GearItemService service;

    private GearItem row(long id) {
        GearItem item = new GearItem();
        item.setId(id);
        item.setCategory("球拍");
        item.setName("装备" + id);
        return item;
    }

    @Test
    @DisplayName("默认每页 12 条，第 1 页不带偏移")
    void firstPageUsesDefaultSize() {
        when(mapper.selectCount(any())).thenReturn(745L);
        when(mapper.selectList(any())).thenReturn(List.of(row(1), row(2)));

        GearItemPage page = service.publicPage(null, null, 1, 0);

        assertEquals(12, page.getPageSize());
        assertEquals(745, page.getTotal());
        assertEquals(1, page.getPage());
        assertEquals(63, page.getPages());
        assertTrue(page.isHasMore());
        assertEquals(2, page.getItems().size());
        assertLimit("LIMIT 12 OFFSET 0");
    }

    @Test
    @DisplayName("第 2 页偏移 12 条")
    void secondPageSkipsFirstTwelve() {
        when(mapper.selectCount(any())).thenReturn(745L);
        when(mapper.selectList(any())).thenReturn(List.of(row(13)));

        GearItemPage page = service.publicPage(null, null, 2, 12);

        assertEquals(2, page.getPage());
        assertLimit("LIMIT 12 OFFSET 12");
    }

    @Test
    @DisplayName("最后一页 hasMore=false")
    void lastPageHasNoMore() {
        when(mapper.selectCount(any())).thenReturn(745L);
        when(mapper.selectList(any())).thenReturn(List.of(row(745)));

        GearItemPage page = service.publicPage(null, null, 63, 12);

        assertLimit("LIMIT 12 OFFSET 744");
        assertFalse(page.isHasMore());
        assertEquals(63, page.getPages());
    }

    @Test
    @DisplayName("非法入参兜底：页码 0 当 1，每页超过 60 收敛到 60")
    void clampsIllegalArguments() {
        when(mapper.selectCount(any())).thenReturn(745L);
        when(mapper.selectList(any())).thenReturn(List.of());

        GearItemPage page = service.publicPage(null, null, 0, 9999);

        assertEquals(1, page.getPage());
        assertEquals(GearItemService.MAX_PAGE_SIZE, page.getPageSize());
        assertLimit("LIMIT 60 OFFSET 0");
    }

    @Test
    @DisplayName("页码越界返回空列表，但仍带回 total/pages 让前端回退")
    void outOfRangePageReturnsEmptyItems() {
        when(mapper.selectCount(any())).thenReturn(745L);

        GearItemPage page = service.publicPage("astra", "球拍", 99, 12);

        assertEquals(0, page.getItems().size());
        assertEquals(745, page.getTotal());
        assertEquals(63, page.getPages());
        assertFalse(page.isHasMore());
        verify(mapper, never()).selectList(any());
    }

    @Test
    @DisplayName("没有符合条件的条目时不查明细，pages=0")
    void emptyResultSkipsListQuery() {
        when(mapper.selectCount(any())).thenReturn(0L);

        GearItemPage page = service.publicPage(null, "球鞋", 1, 12);

        assertEquals(0, page.getTotal());
        assertEquals(0, page.getPages());
        assertFalse(page.isHasMore());
        verify(mapper, never()).selectList(any());
    }

    @Test
    @DisplayName("分页结果带上全部分类及数量，切标签不用再拉全量")
    void pageCarriesCategoryFacets() {
        when(mapper.selectCount(any())).thenReturn(745L);
        when(mapper.selectList(any())).thenReturn(List.of(row(1)));
        when(mapper.selectMaps(any())).thenReturn(List.of(
                Map.of("category", "球服", "cnt", 521L),
                Map.of("category", "球拍", "cnt", 68L)));

        GearItemPage page = service.publicPage(null, null, 1, 12);

        assertEquals(2, page.getCategories().size());
        assertEquals("球服", page.getCategories().get(0).getCategory());
        assertEquals(521, page.getCategories().get(0).getCount());
    }

    @Test
    @DisplayName("空结果也带分类标签，空分类行直接忽略")
    void emptyPageStillCarriesCategories() {
        when(mapper.selectCount(any())).thenReturn(0L);
        Map<String, Object> row = new HashMap<>();
        row.put("category", null);
        row.put("cnt", 3L);
        when(mapper.selectMaps(any())).thenReturn(List.of(row));

        GearItemPage page = service.publicPage(null, "球鞋", 1, 12);

        assertTrue(page.getCategories().isEmpty());
        assertEquals(0, page.getTotal());
    }

    /**
     * 读出明细查询的 lastSql 段，确认 LIMIT/OFFSET 真的拼进了语句。
     *
     * <p>LambdaQueryWrapper 渲染完整 SQL 要依赖 MyBatis-Plus 的列名缓存（需要 Spring 上下文），
     * 纯单测渲染不了；分页恰好全在 {@code last(String)} 这一段里，直接读字段就够。
     */
    @SuppressWarnings("unchecked")
    private void assertLimit(String expected) {
        ArgumentCaptor<Wrapper<GearItem>> captor = ArgumentCaptor.forClass(Wrapper.class);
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
