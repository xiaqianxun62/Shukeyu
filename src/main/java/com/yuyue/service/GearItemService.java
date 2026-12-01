package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.baomidou.mybatisplus.core.conditions.query.QueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.GearCategoryCount;
import com.yuyue.dto.GearImportItem;
import com.yuyue.dto.GearImportResult;
import com.yuyue.dto.GearItemPage;
import com.yuyue.dto.GearItemRequest;
import com.yuyue.entity.GearItem;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.GearItemMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

/**
 * 球友装备展示：公开只读（仅 enabled=1），管理端 CRUD，数据落库。
 *
 * <p>另提供批量导入（{@link #importItems}）：官方商品目录动辄几百上千条，
 * 逐条新增不现实，导入按「商品代码优先、名称+品牌兜底」判定新增还是覆盖。
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class GearItemService {

    /** 单次导入上限：再大就该拆文件，避免一个请求占住连接与事务太久 */
    public static final int MAX_IMPORT_ITEMS = 2000;

    /** 默认每页 12 条：装备墙 4 列 × 3 行正好一屏，翻页不必滚动 */
    public static final int DEFAULT_PAGE_SIZE = 12;

    /** 每页上限：再大就失去分页意义，也容易被当成全量接口刷 */
    public static final int MAX_PAGE_SIZE = 60;

    /** 与 gear_item 列宽一致的校验上限，超长直接判失败而不是让数据库截断 */
    private static final int MAX_CATEGORY = 32;
    private static final int MAX_NAME = 100;
    private static final int MAX_BRAND = 64;
    private static final int MAX_MODEL = 100;
    private static final int MAX_SKU = 32;
    private static final int MAX_SERIES = 32;
    private static final int MAX_ORIGIN = 32;
    private static final int MAX_DESCRIPTION = 2000;
    private static final int MAX_PRICE = 32;
    private static final int MAX_LINK = 255;
    private static final int MAX_PHOTO = 2000;

    private final GearItemMapper mapper;

    /** 公开列表：仅展示中的条目，按分类、排序升序；支持关键词与分类筛选（图片选择器搜索） */
    public List<GearItem> publicList(String keyword, String category) {
        return mapper.selectList(publicWrapper(keyword, category));
    }

    /**
     * 公开列表分页版：装备墙一屏 4 列 × 3 行，745 条一次全下既拖页面也没法画页码。
     *
     * <p>先 count 再取一页，两次查询共用同一套筛选条件（{@link #publicWrapper}），
     * 保证页码与实际数据对得上。页码超出范围返回空列表而不是报错——
     * 前端删条目 / 换分类后停留在旧页码是正常操作。
     */
    public GearItemPage publicPage(String keyword, String category, int page, int pageSize) {
        int current = Math.max(page, 1);
        int size = pageSize <= 0 ? DEFAULT_PAGE_SIZE : Math.min(pageSize, MAX_PAGE_SIZE);

        Long count = mapper.selectCount(publicWrapper(keyword, category));
        long total = count == null ? 0 : count;
        long offset = (long) (current - 1) * size;

        GearItemPage result = (total == 0 || offset >= total)
                ? GearItemPage.of(List.of(), total, current, size)
                : GearItemPage.of(mapper.selectList(publicWrapper(keyword, category)
                        .last("LIMIT " + size + " OFFSET " + offset)), total, current, size);
        // 分类标签要一次给全：分页后前端只看得到当前页，推导不出总共有哪些分类
        result.setCategories(categoryCounts());
        return result;
    }

    /** 在架条目的分类分布（分类标签 + 计数），按条目数从多到少 */
    public List<GearCategoryCount> categoryCounts() {
        List<Map<String, Object>> rows = mapper.selectMaps(new QueryWrapper<GearItem>()
                .select("category", "COUNT(*) AS cnt")
                .eq("enabled", 1)
                .groupBy("category")
                .orderByDesc("cnt")
                .orderByAsc("category"));
        List<GearCategoryCount> counts = new ArrayList<>();
        for (Map<String, Object> row : rows) {
            Object category = row.get("category");
            if (category == null) {
                continue;
            }
            Object cnt = row.get("cnt");
            counts.add(new GearCategoryCount(category.toString(),
                    cnt instanceof Number number ? number.longValue() : 0L));
        }
        return counts;
    }

    /** 公开列表的统一筛选条件：上架中 + 关键词 + 分类，顺序固定为分类/排序/id */
    private LambdaQueryWrapper<GearItem> publicWrapper(String keyword, String category) {
        LambdaQueryWrapper<GearItem> wrapper = new LambdaQueryWrapper<GearItem>()
                .eq(GearItem::getEnabled, 1);
        if (keyword != null && !keyword.isBlank()) {
            String kw = keyword.trim();
            wrapper.and(w -> w.like(GearItem::getName, kw)
                    .or().like(GearItem::getBrand, kw)
                    .or().like(GearItem::getModel, kw)
                    .or().like(GearItem::getCategory, kw)
                    .or().like(GearItem::getSkuCode, kw)
                    .or().like(GearItem::getSeries, kw));
        }
        if (category != null && !category.isBlank()) {
            wrapper.eq(GearItem::getCategory, category.trim());
        }
        return wrapper
                .orderByAsc(GearItem::getCategory)
                .orderByAsc(GearItem::getSort)
                .orderByAsc(GearItem::getId);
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

    /* ==================== 批量导入 ==================== */

    /**
     * 批量导入装备目录。
     *
     * <p>判定规则（顺序固定，保证重复导入同一份文件结果一致）：
     * <ol>
     *   <li>条目带商品代码且库里已有同代码 → 命中该条；</li>
     *   <li>否则按「品牌 + 名称」找；但双方都各自有不同商品代码时不认名称匹配，
     *       避免把两款同名不同货号的商品互相覆盖；</li>
     *   <li>都没命中 → 新增。</li>
     * </ol>
     *
     * <p>命中时：{@code overwrite=true} 覆盖文字字段，图片做并集（官方一款多图、
     * 管理员后补的图都不会丢）；{@code overwrite=false} 只统计跳过、不动库。
     * 排序、卡片尺寸、上架状态属于管理端的版面决定，导入永远不改。
     *
     * @param items     导入条目（中文键 / 英文键均可）
     * @param overwrite 已存在时是否覆盖
     * @param operatorId 操作人，记为新增条目的 created_by
     */
    @Transactional
    public GearImportResult importItems(List<GearImportItem> items, boolean overwrite, Long operatorId) {
        if (items == null || items.isEmpty()) {
            throw new BizException(ErrorCode.PARAM_ERROR, "导入数据为空");
        }
        if (items.size() > MAX_IMPORT_ITEMS) {
            throw new BizException(ErrorCode.PARAM_ERROR,
                    "单次最多导入 " + MAX_IMPORT_ITEMS + " 条，当前 " + items.size() + " 条，请拆分后重试");
        }

        Map<String, GearItem> bySku = new HashMap<>();
        Map<String, GearItem> byName = new HashMap<>();
        for (GearItem row : mapper.selectList(new LambdaQueryWrapper<>())) {
            index(bySku, byName, row);
        }

        GearImportResult result = new GearImportResult();
        result.setTotal(items.size());

        for (int i = 0; i < items.size(); i++) {
            GearImportItem item = items.get(i);
            String reason = validate(item);
            if (reason != null) {
                log.warn("装备导入第 {} 条校验失败: name={}, reason={}",
                        i, item == null ? null : item.getName(), reason);
                result.addFailure(i, item == null ? null : item.getName(), reason);
                continue;
            }

            GearItem existing = findExisting(item, bySku, byName);
            if (existing != null) {
                if (!overwrite) {
                    result.setSkipped(result.getSkipped() + 1);
                    continue;
                }
                applyImport(existing, item);
                mapper.updateById(existing);
                index(bySku, byName, existing);
                result.setUpdated(result.getUpdated() + 1);
                continue;
            }

            GearItem row = new GearItem();
            applyImport(row, item);
            row.setSort(item.getSort() == null ? 0 : item.getSort());
            row.setTileSize("1x1");
            row.setEnabled(1);
            row.setCreatedBy(operatorId);
            mapper.insert(row);
            index(bySku, byName, row);
            result.setCreated(result.getCreated() + 1);
        }

        log.info("装备批量导入完成: 操作人={} total={} created={} updated={} skipped={} failed={}",
                operatorId, result.getTotal(), result.getCreated(), result.getUpdated(),
                result.getSkipped(), result.getFailed());
        return result;
    }

    /** 导入/新增共用的字段落地；排序、卡片尺寸、上架状态不在这里动 */
    private void applyImport(GearItem row, GearImportItem item) {
        row.setCategory(item.getCategory().trim());
        row.setName(item.getName().trim());
        row.setBrand(blankToNull(item.getBrand()));
        row.setModel(blankToNull(item.getModel()));
        row.setSkuCode(blankToNull(item.getSkuCode()));
        row.setSeries(blankToNull(item.getSeries()));
        row.setOriginPlace(blankToNull(item.getOriginPlace()));
        row.setDescription(blankToNull(item.getDescription()));
        row.setPrice(blankToNull(item.getPrice()));
        row.setLink(blankToNull(item.getLink()));
        row.setPhotos(mergePhotos(row.getPhotos(), item.getPhotoUrl()));
    }

    /** 商品代码优先、名称+品牌兜底；双方各有不同货号时不按名称硬配 */
    private GearItem findExisting(GearImportItem item, Map<String, GearItem> bySku, Map<String, GearItem> byName) {
        if (notBlank(item.getSkuCode())) {
            GearItem hit = bySku.get(skuKey(item.getSkuCode()));
            if (hit != null) {
                return hit;
            }
        }
        GearItem byNameHit = byName.get(nameKey(item.getBrand(), item.getName()));
        if (byNameHit == null) {
            return null;
        }
        if (notBlank(item.getSkuCode()) && notBlank(byNameHit.getSkuCode())) {
            return null;
        }
        return byNameHit;
    }

    /** 把一条装备登记进两张索引表：同代码多图的两行会落到同一个对象上 */
    private void index(Map<String, GearItem> bySku, Map<String, GearItem> byName, GearItem row) {
        if (row == null) {
            return;
        }
        if (notBlank(row.getSkuCode())) {
            bySku.putIfAbsent(skuKey(row.getSkuCode()), row);
        }
        if (notBlank(row.getName())) {
            byName.putIfAbsent(nameKey(row.getBrand(), row.getName()), row);
        }
    }

    /** 图片并集：保留已有顺序，逐行去重，空串视为无图 */
    private static String mergePhotos(String existing, String incoming) {
        if (incoming == null || incoming.isBlank()) {
            return blankToNull(existing);
        }
        String merged = existing == null ? "" : existing;
        StringBuilder sb = new StringBuilder(merged.trim());
        for (String raw : incoming.split("\\R")) {
            String url = raw.trim();
            if (url.isEmpty() || containsLine(sb, url)) {
                continue;
            }
            if (sb.length() > 0) {
                sb.append('\n');
            }
            sb.append(url);
        }
        return sb.length() == 0 ? null : sb.toString();
    }

    /** 逐行精确比对（两侧补换行，避免「URL 是另一条的子串」误判） */
    private static boolean containsLine(CharSequence text, String line) {
        return ("\n" + text + "\n").contains("\n" + line + "\n");
    }

    /** 返回失败原因；null 表示通过 */
    private static String validate(GearImportItem item) {
        if (item == null) return "条目为空";
        if (isBlank(item.getCategory())) return "分类不能为空";
        if (isBlank(item.getName())) return "装备名称不能为空";
        if (tooLong(item.getCategory(), MAX_CATEGORY)) return "分类超过 " + MAX_CATEGORY + " 字";
        if (tooLong(item.getName(), MAX_NAME)) return "装备名称超过 " + MAX_NAME + " 字";
        if (tooLong(item.getBrand(), MAX_BRAND)) return "品牌超过 " + MAX_BRAND + " 字";
        if (tooLong(item.getModel(), MAX_MODEL)) return "型号超过 " + MAX_MODEL + " 字";
        if (tooLong(item.getSkuCode(), MAX_SKU)) return "商品代码超过 " + MAX_SKU + " 字";
        if (tooLong(item.getSeries(), MAX_SERIES)) return "系列超过 " + MAX_SERIES + " 字";
        if (tooLong(item.getOriginPlace(), MAX_ORIGIN)) return "产地超过 " + MAX_ORIGIN + " 字";
        if (tooLong(item.getDescription(), MAX_DESCRIPTION)) return "简介超过 " + MAX_DESCRIPTION + " 字";
        if (tooLong(item.getPrice(), MAX_PRICE)) return "参考价格超过 " + MAX_PRICE + " 字";
        if (tooLong(item.getLink(), MAX_LINK)) return "参考链接超过 " + MAX_LINK + " 字";
        if (tooLong(item.getPhotoUrl(), MAX_PHOTO)) return "图片 URL 超过 " + MAX_PHOTO + " 字";
        return null;
    }

    private static boolean tooLong(String value, int max) {
        return value != null && value.trim().length() > max;
    }

    /** 货号比较不区分大小写与首尾空格（官方文件里 SHB 与 shb 是同一款） */
    private static String skuKey(String skuCode) {
        return skuCode.trim().toUpperCase(Locale.ROOT);
    }

    private static String nameKey(String brand, String name) {
        String b = brand == null ? "" : brand.trim().toLowerCase(Locale.ROOT);
        String n = name == null ? "" : name.trim().toLowerCase(Locale.ROOT);
        return b + "|" + n;
    }

    private static boolean notBlank(String s) {
        return s != null && !s.isBlank();
    }

    private static boolean isBlank(String s) {
        return s == null || s.isBlank();
    }

    private void apply(GearItem row, GearItemRequest req) {
        row.setCategory(req.getCategory().trim());
        row.setName(req.getName().trim());
        row.setBrand(blankToNull(req.getBrand()));
        row.setModel(blankToNull(req.getModel()));
        row.setSkuCode(blankToNull(req.getSkuCode()));
        row.setSeries(blankToNull(req.getSeries()));
        row.setOriginPlace(blankToNull(req.getOriginPlace()));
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
