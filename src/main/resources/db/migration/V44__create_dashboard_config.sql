-- 首页数据看板可配置化：指标卡显隐 + ELO 分段（支持精确值，如 min=1200 且 max=1200 即「=1200」）
CREATE TABLE `dashboard_config` (
    `id`                BIGINT  NOT NULL COMMENT '固定为 1，单行配置',
    `show_users`        TINYINT NOT NULL DEFAULT 1 COMMENT '显示注册球友指标',
    `show_games`        TINYINT NOT NULL DEFAULT 1,
    `show_matches`      TINYINT NOT NULL DEFAULT 1,
    `show_registrations` TINYINT NOT NULL DEFAULT 1,
    `show_last7`        TINYINT NOT NULL DEFAULT 1 COMMENT '显示近7日场次图',
    `show_rating`       TINYINT NOT NULL DEFAULT 1 COMMENT '显示ELO分布图',
    `create_time`       DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`       DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='数据看板显示配置';
INSERT INTO `dashboard_config` (`id`) VALUES (1);

CREATE TABLE `elo_bucket` (
    `id`          BIGINT      NOT NULL AUTO_INCREMENT,
    `label`       VARCHAR(32) NOT NULL COMMENT '展示标签，如 =1200 / 1200-1399',
    `min_rating`  INT         NULL COMMENT '下限（含），NULL=无下限',
    `max_rating`  INT         NULL COMMENT '上限（含），NULL=无上限；min=max 即精确值',
    `sort`        INT         NOT NULL DEFAULT 0 COMMENT '展示顺序（越小越靠前）',
    `deleted`     TINYINT     NOT NULL DEFAULT 0,
    `create_time` DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_sort` (`sort`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='ELO分布自定义分段';

-- 默认四段（与原硬编码一致）
INSERT INTO `elo_bucket` (`label`, `min_rating`, `max_rating`, `sort`) VALUES
  ('<1000',      NULL,  999,  0),
  ('1000-1199',  1000, 1199, 1),
  ('1200-1399',  1200, 1399, 2),
  ('≥1400',      1400, NULL, 3);
