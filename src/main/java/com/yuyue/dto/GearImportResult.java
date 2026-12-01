package com.yuyue.dto;

import lombok.Data;

import java.util.ArrayList;
import java.util.List;

/**
 * 批量导入结果：让调用方一眼看出「写进去多少、跳过多少、哪几条没进来」。
 *
 * <p>total = created + updated + skipped + failed，失败明细最多回传
 * {@link #MAX_FAILURES} 条，避免一个格式全错的 700 条文件把响应撑爆；
 * 完整原因同时按条打 WARN 日志。
 */
@Data
public class GearImportResult {

    /** 响应里最多带回多少条失败明细 */
    public static final int MAX_FAILURES = 20;

    /** 本次提交的条目数 */
    private int total;
    /** 新增 */
    private int created;
    /** 按商品代码/名称匹配到已有条目并覆盖 */
    private int updated;
    /** 已存在且 overwrite=false，未改动 */
    private int skipped;
    /** 校验不通过或写入失败 */
    private int failed;

    /** 失败明细（最多 MAX_FAILURES 条） */
    private List<Failure> failures = new ArrayList<>();

    public void addFailure(int index, String name, String reason) {
        failed++;
        if (failures.size() < MAX_FAILURES) {
            failures.add(new Failure(index, name, reason));
        }
    }

    @Data
    public static class Failure {
        /** 在请求数组里的下标，从 0 开始 */
        private final int index;
        private final String name;
        private final String reason;
    }
}
