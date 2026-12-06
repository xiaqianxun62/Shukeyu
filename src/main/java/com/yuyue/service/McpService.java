package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.McpMatchPage;
import com.yuyue.dto.McpMatchRequest;
import com.yuyue.entity.McpMatch;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.McpMatchMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

/**
 * 接收 MCP 采集到的赛事线索：按 (name, start_date) 幂等写入，重复推送只刷新字段。
 *
 * <p>线索池只增不减地累积，管理页按页读（{@link #page}），确认是垃圾的线索可软删（{@link #delete}）。
 *
 * <p>对外展示是另一条口径：MCP 直推的内容没经过人工核对，默认 {@code published=0}（待审核），
 * 管理员在管理页逐条上架后才进入赛事广场（{@link #publicPage}）。
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class McpService {

    /** 默认每页 20 条：一屏能看完，又不至于翻页太频繁 */
    public static final int DEFAULT_PAGE_SIZE = 20;

    /** 每页上限：线索池只会越来越大，不设上限等于给了个全量接口 */
    public static final int MAX_PAGE_SIZE = 100;

    /** 赛事广场默认每页 12 场：官网一屏 3 列 × 4 行 */
    public static final int DEFAULT_PUBLIC_PAGE_SIZE = 12;

    private final McpMatchMapper mapper;

    public Map<String, Object> save(McpMatchRequest req) {
        String name = req.getName() == null ? "" : req.getName().trim();
        if (name.length() < 4) {
            throw new BizException(ErrorCode.PARAM_ERROR, "赛事名称过短");
        }
        if (name.length() > 128) {
            name = name.substring(0, 128);
        }

        LocalDate startDate = parseDate(req.getStartDate());
        LambdaQueryWrapper<McpMatch> query = new LambdaQueryWrapper<McpMatch>().eq(McpMatch::getName, name);
        if (startDate == null) query.isNull(McpMatch::getStartDate);
        else query.eq(McpMatch::getStartDate, startDate);
        McpMatch existing = mapper.selectOne(query);

        boolean duplicate = existing != null;
        McpMatch row = existing == null ? new McpMatch() : existing;
        row.setName(name);
        row.setStartDate(startDate);
        row.setPlace(trimToNull(req.getPlace(), 128));
        row.setDeadline(parseDate(req.getDeadline()));
        row.setFee(trimToNull(req.getFee(), 64));
        row.setOrganizer(trimToNull(req.getOrganizer(), 128));
        row.setLink(trimToNull(req.getLink(), 512));
        row.setSource(trimToNull(req.getSource(), 16));
        row.setUpdateTime(LocalDateTime.now());

        if (duplicate) mapper.updateById(row);
        else mapper.insert(row);

        Map<String, Object> result = new HashMap<>();
        result.put("status", duplicate ? "duplicate" : "saved");
        result.put("id", row.getId());
        result.put("name", name);
        return result;
    }

    /**
     * 线索分页：按入库时间倒序，最近抓到的排在最前（管理页要看的正是「这轮又抓到了什么」）。
     *
     * <p>{@code status} 只看日期维度，不看报名状态：
     * upcoming=比赛日期在今天及以后，past=已结束，undated=日期没抽出来（{@code start_date} 为 NULL）。
     * 空值/未知值一律当 all，避免前端传错就 500。
     */
    public McpMatchPage page(String keyword, String source, String status, String published,
                             int page, int pageSize) {
        int current = Math.max(page, 1);
        int size = pageSize <= 0 ? DEFAULT_PAGE_SIZE : Math.min(pageSize, MAX_PAGE_SIZE);

        Long count = mapper.selectCount(queryWrapper(keyword, source, status, published));
        long total = count == null ? 0 : count;
        if (total == 0) {
            return McpMatchPage.of(List.of(), 0, current, size);
        }
        long offset = (long) (current - 1) * size;
        if (offset >= total) {
            return McpMatchPage.of(List.of(), total, current, size);
        }
        List<McpMatch> items = mapper.selectList(queryWrapper(keyword, source, status, published)
                .last("LIMIT " + size + " OFFSET " + offset));
        return McpMatchPage.of(items, total, current, size);
    }

    /**
     * 赛事广场（未登录可看）：只出已上架、且还没比完的赛事。
     *
     * <p>排序按比赛日期从近到远，日期待定的排在最后——广场是「找下一场去哪打」，
     * 不是线索池那种按抓取时间倒序。已结束的不再露出，免得每年都要人工清一遍。
     */
    public McpMatchPage publicPage(String keyword, int page, int pageSize) {
        int current = Math.max(page, 1);
        int size = pageSize <= 0 ? DEFAULT_PUBLIC_PAGE_SIZE : Math.min(pageSize, MAX_PAGE_SIZE);

        Long count = mapper.selectCount(publicWrapper(keyword));
        long total = count == null ? 0 : count;
        if (total == 0) {
            return McpMatchPage.of(List.of(), 0, current, size);
        }
        long offset = (long) (current - 1) * size;
        if (offset >= total) {
            return McpMatchPage.of(List.of(), total, current, size);
        }
        // 「日期待定」排在最后：MySQL 里 start_date IS NULL 为 0/1，升序正好把有日期的推前面
        List<McpMatch> items = mapper.selectList(publicWrapper(keyword)
                .last("ORDER BY start_date IS NULL, start_date ASC, id DESC LIMIT " + size + " OFFSET " + offset));
        return McpMatchPage.of(items, total, current, size);
    }

    /** 上架 / 下架：只在人工确认「这条确实是赛事、信息没错」之后才对外可见 */
    public void setPublished(Long id, boolean published) {
        McpMatch row = mapper.selectById(id);
        if (row == null) {
            throw new BizException(ErrorCode.NOT_FOUND, "赛事线索不存在");
        }
        McpMatch update = new McpMatch();
        update.setId(id);
        update.setPublished(published ? 1 : 0);
        update.setUpdateTime(LocalDateTime.now());
        mapper.updateById(update);
        log.info("MCP赛事线索{}: id={}, name={}", published ? "上架" : "下架", id, row.getName());
    }

    /** 删除线索（逻辑删除）：抓错的旧文、标题党、无关通知都由管理员在这里清掉 */
    public void delete(Long id) {
        McpMatch row = mapper.selectById(id);
        if (row == null) {
            throw new BizException(ErrorCode.NOT_FOUND, "赛事线索不存在");
        }
        mapper.deleteById(id);
        log.info("MCP赛事线索删除: id={}, name={}", id, row.getName());
    }

    /** 赛事广场的统一条件：已上架 + 未结束（日期在今天及以后，或日期待定）+ 关键词 */
    private LambdaQueryWrapper<McpMatch> publicWrapper(String keyword) {
        LambdaQueryWrapper<McpMatch> wrapper = new LambdaQueryWrapper<McpMatch>()
                .eq(McpMatch::getPublished, 1)
                .and(w -> w.ge(McpMatch::getStartDate, LocalDate.now())
                        .or().isNull(McpMatch::getStartDate));
        if (keyword != null && !keyword.isBlank()) {
            String kw = keyword.trim();
            wrapper.and(w -> w.like(McpMatch::getName, kw)
                    .or().like(McpMatch::getPlace, kw)
                    .or().like(McpMatch::getOrganizer, kw));
        }
        return wrapper;
    }

    /** 线索查询的统一条件：关键词 + 来源 + 日期状态 + 上架状态，排序固定为入库时间倒序 */
    private LambdaQueryWrapper<McpMatch> queryWrapper(String keyword, String source, String status,
                                                      String published) {
        LambdaQueryWrapper<McpMatch> wrapper = new LambdaQueryWrapper<>();
        String shelf = published == null ? "" : published.trim().toLowerCase(Locale.ROOT);
        if ("online".equals(shelf)) {
            wrapper.eq(McpMatch::getPublished, 1);
        } else if ("pending".equals(shelf)) {
            wrapper.eq(McpMatch::getPublished, 0);
        }
        if (keyword != null && !keyword.isBlank()) {
            String kw = keyword.trim();
            wrapper.and(w -> w.like(McpMatch::getName, kw)
                    .or().like(McpMatch::getPlace, kw)
                    .or().like(McpMatch::getOrganizer, kw));
        }
        if (source != null && !source.isBlank()) {
            wrapper.eq(McpMatch::getSource, source.trim());
        }
        String state = status == null ? "" : status.trim().toLowerCase(Locale.ROOT);
        LocalDate today = LocalDate.now();
        switch (state) {
            case "upcoming" -> wrapper.ge(McpMatch::getStartDate, today);
            case "past" -> wrapper.lt(McpMatch::getStartDate, today);
            case "undated" -> wrapper.isNull(McpMatch::getStartDate);
            default -> {
                // all：不加日期条件
            }
        }
        return wrapper.orderByDesc(McpMatch::getCreateTime).orderByDesc(McpMatch::getId);
    }

    private static LocalDate parseDate(String value) {
        if (value == null || value.isBlank()) return null;
        try {
            return LocalDate.parse(value.trim());
        } catch (Exception ignored) {
            return null;
        }
    }

    private static String trimToNull(String value, int max) {
        if (value == null || value.isBlank()) return null;
        String trimmed = value.trim();
        return trimmed.length() <= max ? trimmed : trimmed.substring(0, max);
    }
}
