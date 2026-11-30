package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.GearItemRequest;
import com.yuyue.entity.GearItem;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.GearItemMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;

import java.util.List;

/** 球友装备展示：公开只读（仅 enabled=1），管理端 CRUD，数据落库 */
@Slf4j
@Service
@RequiredArgsConstructor
public class GearItemService {

    private final GearItemMapper mapper;

    /** 公开列表：仅展示中的条目，按分类、排序升序；支持关键词与分类筛选（图片选择器搜索） */
    public List<GearItem> publicList(String keyword, String category) {
        LambdaQueryWrapper<GearItem> wrapper = new LambdaQueryWrapper<GearItem>()
                .eq(GearItem::getEnabled, 1);
        if (keyword != null && !keyword.isBlank()) {
            String kw = keyword.trim();
            wrapper.and(w -> w.like(GearItem::getName, kw)
                    .or().like(GearItem::getBrand, kw)
                    .or().like(GearItem::getModel, kw)
                    .or().like(GearItem::getCategory, kw));
        }
        if (category != null && !category.isBlank()) {
            wrapper.eq(GearItem::getCategory, category.trim());
        }
        return mapper.selectList(wrapper
                .orderByAsc(GearItem::getCategory)
                .orderByAsc(GearItem::getSort)
                .orderByAsc(GearItem::getId));
    }

    /** 管理列表：全部条目（含隐藏），按分类、排序升序 */
    public List<GearItem> adminList() {
        return mapper.selectList(new LambdaQueryWrapper<GearItem>()
                .orderByAsc(GearItem::getCategory)
                .orderByAsc(GearItem::getSort)
                .orderByAsc(GearItem::getId));
    }

    public GearItem detail(Long id) {
        GearItem row = mapper.selectById(id);
        if (row == null) throw new BizException(ErrorCode.NOT_FOUND, "装备条目不存在");
        return row;
    }

    public GearItem create(GearItemRequest req, Long operatorId) {
        GearItem row = new GearItem();
        apply(row, req);
        row.setCreatedBy(operatorId);
        mapper.insert(row);
        log.info("装备展示新增: id={}, name={}", row.getId(), row.getName());
        return row;
    }

    public GearItem update(Long id, GearItemRequest req, Long operatorId) {
        GearItem row = detail(id);
        apply(row, req);
        row.setCreatedBy(operatorId);
        mapper.updateById(row);
        log.info("装备展示更新: id={}, name={}", id, row.getName());
        return row;
    }

    public void delete(Long id) {
        detail(id);
        mapper.deleteById(id);
        log.info("装备展示删除: id={}", id);
    }

    private void apply(GearItem row, GearItemRequest req) {
        row.setCategory(req.getCategory().trim());
        row.setName(req.getName().trim());
        row.setBrand(blankToNull(req.getBrand()));
        row.setModel(blankToNull(req.getModel()));
        row.setDescription(blankToNull(req.getDescription()));
        row.setPrice(blankToNull(req.getPrice()));
        row.setLink(blankToNull(req.getLink()));
        row.setPhotos(req.getPhotos() == null || req.getPhotos().isBlank() ? null : req.getPhotos().trim());
        row.setSort(req.getSort() == null ? 0 : req.getSort());
        String size = req.getTileSize();
        row.setTileSize(size != null && (size.equals("2x1") || size.equals("2x2")) ? size : "1x1");
        row.setEnabled(req.getEnabled() == null || req.getEnabled() == 1 ? 1 : 0);
    }

    private static String blankToNull(String s) {
        if (s == null) return null;
        String t = s.trim();
        return t.isEmpty() ? null : t;
    }
}
