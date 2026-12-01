package com.yuyue.service;

import com.yuyue.dto.GearImportItem;
import com.yuyue.dto.GearImportResult;
import com.yuyue.entity.GearItem;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.GearItemMapper;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;

import java.util.ArrayList;
import java.util.List;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

/**
 * 装备批量导入：只测「同一份官方文件反复导会出现什么」，不碰数据库。
 *
 * <p>三件事必须成立，否则 745 条数据每导一次就多一份：
 * 商品代码命中即更新、同名不同货号不互相覆盖、一款多图合并成一条。
 */
@ExtendWith(MockitoExtension.class)
class GearItemServiceImportTest {

    @Mock private GearItemMapper mapper;
    @InjectMocks private GearItemService service;

    private GearImportItem item(String sku, String name, String photo) {
        GearImportItem i = new GearImportItem();
        i.setCategory("球拍");
        i.setName(name);
        i.setBrand("YONEX");
        i.setModel(name);
        i.setSkuCode(sku);
        i.setPrice("¥2080");
        i.setPhotoUrl(photo);
        i.setSeries("天斧系列");
        i.setOriginPlace("日本");
        i.setDescription("产 地：日本");
        i.setLink("https://www.yonex.cn/home/index/mall_detail/id/100");
        return i;
    }

    private GearItem existing(String sku, String name, String photos) {
        GearItem row = new GearItem();
        row.setId(9L);
        row.setCategory("球拍");
        row.setName(name);
        row.setBrand("YONEX");
        row.setSkuCode(sku);
        row.setPhotos(photos);
        row.setSort(5);
        row.setTileSize("2x2");
        row.setEnabled(0);
        row.setCreatedBy(1L);
        return row;
    }

    @Test
    @DisplayName("新条目按商品代码插入，排序/尺寸/上架走默认值")
    void insertsNewItems() {
        when(mapper.selectList(any())).thenReturn(List.of());

        GearImportResult result = service.importItems(
                List.of(item("AX100ZZYX", "ASTROX 100 ZZ", "https://img/1.jpg")), true, 7L);

        assertEquals(1, result.getTotal());
        assertEquals(1, result.getCreated());
        assertEquals(0, result.getUpdated());

        ArgumentCaptor<GearItem> captor = ArgumentCaptor.forClass(GearItem.class);
        verify(mapper).insert(captor.capture());
        GearItem saved = captor.getValue();
        assertEquals("AX100ZZYX", saved.getSkuCode());
        assertEquals("https://img/1.jpg", saved.getPhotos());
        assertEquals(0, saved.getSort());
        assertEquals("1x1", saved.getTileSize());
        assertEquals(1, saved.getEnabled());
        assertEquals(7L, saved.getCreatedBy());
    }

    @Test
    @DisplayName("重复导入同一份文件：按商品代码更新，不新增行")
    void updatesBySkuInsteadOfDuplicating() {
        GearItem old = existing("AX100ZZYX", "ASTROX 100 ZZ", "https://img/1.jpg");
        when(mapper.selectList(any())).thenReturn(List.of(old));

        GearImportResult result = service.importItems(
                List.of(item("ax100zzyx", "ASTROX 100 ZZ", "https://img/1.jpg")), true, 7L);

        assertEquals(0, result.getCreated());
        assertEquals(1, result.getUpdated());
        verify(mapper, never()).insert(any(GearItem.class));
        verify(mapper).updateById(old);
        // 版面决定不属于导入：排序、卡片尺寸、上下架状态保持管理端设置
        assertEquals(5, old.getSort());
        assertEquals("2x2", old.getTileSize());
        assertEquals(0, old.getEnabled());
        assertEquals(1L, old.getCreatedBy());
    }

    @Test
    @DisplayName("同款多图合并进 photos，不重复也不丢管理员后补的图")
    void mergesPhotos() {
        GearItem old = existing("AX100ZZYX", "ASTROX 100 ZZ", "https://img/admin.jpg");
        when(mapper.selectList(any())).thenReturn(List.of(old));

        service.importItems(List.of(item("AX100ZZYX", "ASTROX 100 ZZ", "https://img/1.jpg")), true, 7L);

        assertEquals("https://img/admin.jpg\nhttps://img/1.jpg", old.getPhotos());
    }

    @Test
    @DisplayName("overwrite=false 时已存在的只跳过，不动库")
    void skipsExistingWhenOverwriteDisabled() {
        GearItem old = existing("AX100ZZYX", "ASTROX 100 ZZ", "https://img/1.jpg");
        when(mapper.selectList(any())).thenReturn(List.of(old));

        GearImportResult result = service.importItems(
                List.of(item("AX100ZZYX", "ASTROX 100 ZZ", "https://img/2.jpg")), false, 7L);

        assertEquals(1, result.getSkipped());
        assertEquals(0, result.getUpdated());
        verify(mapper, never()).updateById(any(GearItem.class));
        assertEquals("https://img/1.jpg", old.getPhotos());
    }

    @Test
    @DisplayName("同名但各自有不同商品代码：视为两款不同商品")
    void doesNotMergeDifferentSkusSharingName() {
        GearItem other = existing("AX88SGEX", "ASTROX 88S GAME", null);
        when(mapper.selectList(any())).thenReturn(List.of(other));

        GearImportResult result = service.importItems(
                List.of(item("AX88SPRO", "ASTROX 88S GAME", "https://img/x.jpg")), true, 7L);

        assertEquals(1, result.getCreated());
        assertEquals(0, result.getUpdated());
        verify(mapper, never()).updateById(any(GearItem.class));
    }

    @Test
    @DisplayName("手工录入的同名条目（无货号）被官方数据补上货号")
    void fillsSkuForManualRowMatchedByName() {
        GearItem manual = existing(null, "ASTROX 100 ZZ", null);
        when(mapper.selectList(any())).thenReturn(List.of(manual));

        GearImportResult result = service.importItems(
                List.of(item("AX100ZZYX", "ASTROX 100 ZZ", "https://img/1.jpg")), true, 7L);

        assertEquals(1, result.getUpdated());
        assertEquals("AX100ZZYX", manual.getSkuCode());
    }

    @Test
    @DisplayName("校验失败记一条明细，不影响同批其它条目")
    void recordsInvalidRowsAndKeepsGoing() {
        when(mapper.selectList(any())).thenReturn(List.of());

        GearImportItem bad = item("AX1", "ASTROX 1", null);
        bad.setCategory("  ");
        GearImportItem tooLong = item("AX2", "ASTROX 2", null);
        tooLong.setName("拍".repeat(101));

        GearImportResult result = service.importItems(
                List.of(bad, tooLong, item("AX3", "ASTROX 3", null)), true, 7L);

        assertEquals(3, result.getTotal());
        assertEquals(1, result.getCreated());
        assertEquals(2, result.getFailed());
        assertEquals(2, result.getFailures().size());
        assertEquals(0, result.getFailures().get(0).getIndex());
        assertTrue(result.getFailures().get(1).getReason().contains("装备名称"));
    }

    @Test
    @DisplayName("空数组 / 超过单次上限直接拒绝")
    void rejectsEmptyAndOversizedBatches() {
        assertThrows(BizException.class, () -> service.importItems(List.of(), true, 7L));

        List<GearImportItem> huge = new ArrayList<>();
        for (int i = 0; i <= GearItemService.MAX_IMPORT_ITEMS; i++) {
            huge.add(item("SKU" + i, "装备" + i, null));
        }
        assertThrows(BizException.class, () -> service.importItems(huge, true, 7L));
        verify(mapper, times(0)).insert(any(GearItem.class));
    }

    @Test
    @DisplayName("空图片不覆盖已有图片")
    void blankPhotoKeepsExisting() {
        GearItem old = existing("AX100ZZYX", "ASTROX 100 ZZ", "https://img/1.jpg");
        when(mapper.selectList(any())).thenReturn(List.of(old));

        service.importItems(List.of(item("AX100ZZYX", "ASTROX 100 ZZ", "  ")), true, 7L);

        assertEquals("https://img/1.jpg", old.getPhotos());
    }

    @Test
    @DisplayName("无货号的条目按「品牌+名称」匹配")
    void matchesByBrandAndNameWhenSkuMissing() {
        GearItem old = existing(null, "AC148-3EX湿润型手胶", null);
        when(mapper.selectList(any())).thenReturn(List.of(old));

        GearImportResult result = service.importItems(
                List.of(item(null, "AC148-3EX湿润型手胶", "https://img/grip.jpg")), true, 7L);

        assertEquals(1, result.getUpdated());
        assertEquals("https://img/grip.jpg", old.getPhotos());
        assertNull(old.getSkuCode());
    }
}
