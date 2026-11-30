package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.dto.DashboardConfigResponse;
import com.yuyue.entity.DashboardConfig;
import com.yuyue.entity.EloBucket;
import com.yuyue.mapper.DashboardConfigMapper;
import com.yuyue.mapper.EloBucketMapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.exception.BizException;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.ArrayList;
import java.util.List;

/** 数据看板显示配置：指标卡显隐 + ELO 自定义分段，落库 */
@Slf4j
@Service
@RequiredArgsConstructor
public class DashboardConfigService {

    private final DashboardConfigMapper configMapper;
    private final EloBucketMapper bucketMapper;

    private DashboardConfig config() {
        DashboardConfig c = configMapper.selectById(DashboardConfig.SINGLETON_ID);
        if (c == null) {
            c = new DashboardConfig();
            c.setId(DashboardConfig.SINGLETON_ID);
            c.setShowUsers(1); c.setShowGames(1); c.setShowMatches(1);
            c.setShowRegistrations(1); c.setShowLast7(1); c.setShowRating(1);
            configMapper.insert(c);
        }
        return c;
    }

    /** 读取配置（管理页用） */
    public DashboardConfigResponse get() {
        DashboardConfig c = config();
        List<DashboardConfigResponse.BucketItem> buckets = buckets().stream()
                .map(b -> DashboardConfigResponse.BucketItem.builder()
                        .id(b.getId())
                        .label(b.getLabel())
                        .minRating(b.getMinRating())
                        .maxRating(b.getMaxRating())
                        .sort(b.getSort())
                        .build())
                .toList();
        return DashboardConfigResponse.builder()
                .showUsers(on(c.getShowUsers()))
                .showGames(on(c.getShowGames()))
                .showMatches(on(c.getShowMatches()))
                .showRegistrations(on(c.getShowRegistrations()))
                .showLast7(on(c.getShowLast7()))
                .showRating(on(c.getShowRating()))
                .buckets(buckets)
                .build();
    }

    /** 分段列表（按 sort 升序，供 StatsService 统计用） */
    public List<EloBucket> buckets() {
        return bucketMapper.selectList(new LambdaQueryWrapper<EloBucket>()
                .orderByAsc(EloBucket::getSort)
                .orderByAsc(EloBucket::getId));
    }

    /** 更新配置：显隐开关 + 分段整体覆盖（逻辑删除旧分段，插新分段） */
    @Transactional
    public DashboardConfigResponse update(DashboardConfigResponse.Patch patch) {
        DashboardConfig c = config();
        if (patch != null) {
            if (patch.getShowUsers() != null) c.setShowUsers(patch.getShowUsers() ? 1 : 0);
            if (patch.getShowGames() != null) c.setShowGames(patch.getShowGames() ? 1 : 0);
            if (patch.getShowMatches() != null) c.setShowMatches(patch.getShowMatches() ? 1 : 0);
            if (patch.getShowRegistrations() != null) c.setShowRegistrations(patch.getShowRegistrations() ? 1 : 0);
            if (patch.getShowLast7() != null) c.setShowLast7(patch.getShowLast7() ? 1 : 0);
            if (patch.getShowRating() != null) c.setShowRating(patch.getShowRating() ? 1 : 0);
            configMapper.updateById(c);

            if (patch.getBuckets() != null) {
                // 整体覆盖：软删所有旧分段，再插新分段（保留 id 也没意义，统一新插入）
                for (EloBucket old : buckets()) {
                    bucketMapper.deleteById(old.getId());
                }
                int sort = 0;
                for (DashboardConfigResponse.BucketPatch p : patch.getBuckets()) {
                    if (p == null || p.getLabel() == null || p.getLabel().isBlank()) continue;
                    if (p.getMinRating() != null && p.getMaxRating() != null
                            && p.getMinRating() > p.getMaxRating()) {
                        throw new BizException(ErrorCode.PARAM_ERROR, "分段下限不能大于上限：" + p.getLabel());
                    }
                    EloBucket b = new EloBucket();
                    b.setLabel(p.getLabel().trim());
                    b.setMinRating(p.getMinRating());
                    b.setMaxRating(p.getMaxRating());
                    b.setSort(sort++);
                    bucketMapper.insert(b);
                }
            }
        }
        log.info("数据看板配置更新完成");
        return get();
    }

    private static boolean on(Integer v) {
        return v != null && v == 1;
    }
}
