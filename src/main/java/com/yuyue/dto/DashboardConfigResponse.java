package com.yuyue.dto;

import lombok.Builder;
import lombok.Data;

import java.util.List;
import java.util.Map;

/** 看板配置（管理页读取/编辑） */
@Data
@Builder
public class DashboardConfigResponse {

    private boolean showUsers;
    private boolean showGames;
    private boolean showMatches;
    private boolean showRegistrations;
    private boolean showLast7;
    private boolean showRating;
    private List<BucketItem> buckets;

    @Data
    @Builder
    public static class BucketItem {
        private Long id;
        private String label;
        private Integer minRating;
        private Integer maxRating;
        private Integer sort;
    }

    /** 管理页提交的分段（id 为空表示新增） */
    @Data
    public static class BucketPatch {
        private Long id;
        private String label;
        private Integer minRating;
        private Integer maxRating;
    }

    /** 管理页提交的整体配置 */
    @Data
    public static class Patch {
        private Boolean showUsers;
        private Boolean showGames;
        private Boolean showMatches;
        private Boolean showRegistrations;
        private Boolean showLast7;
        private Boolean showRating;
        private List<BucketPatch> buckets;
    }

    public static Map<String, Boolean> toVisibilityMap(DashboardConfigResponse c) {
        return Map.of(
                "users", c.isShowUsers(),
                "games", c.isShowGames(),
                "matches", c.isShowMatches(),
                "registrations", c.isShowRegistrations(),
                "last7", c.isShowLast7(),
                "rating", c.isShowRating());
    }
}
