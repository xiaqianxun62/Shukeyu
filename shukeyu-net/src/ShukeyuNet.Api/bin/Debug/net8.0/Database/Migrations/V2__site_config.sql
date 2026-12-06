-- 站点配置域：从 Java Flyway V40/V41/V42/V44 对齐，使用 IF NOT EXISTS 与已有库共存。

CREATE TABLE IF NOT EXISTS `culture_info` (
  `id`          BIGINT       NOT NULL COMMENT '固定为 1，单行配置',
  `enabled`     TINYINT      NOT NULL DEFAULT 0 COMMENT '1=官网首页展示',
  `title`       VARCHAR(100) NOT NULL DEFAULT '数科羽俱乐部' COMMENT '俱乐部名称',
  `slogan`      VARCHAR(200) NOT NULL DEFAULT '' COMMENT '一句话口号',
  `intro`       TEXT         NULL COMMENT '俱乐部介绍（多行）',
  `core_values` TEXT         NULL COMMENT '核心价值观（每行一条）',
  `photos`      TEXT         NULL COMMENT '活动照片 URL，换行分隔',
  `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='俱乐部文化基础配置';

INSERT INTO `culture_info` (`id`, `enabled`, `title`, `slogan`, `intro`, `core_values`, `photos`)
SELECT 1, 0, '数科羽俱乐部', '', '', '', ''
WHERE NOT EXISTS (SELECT 1 FROM `culture_info` WHERE `id` = 1);

CREATE TABLE IF NOT EXISTS `culture_timeline` (
  `id`          BIGINT       NOT NULL AUTO_INCREMENT,
  `event_date`  DATE         NOT NULL COMMENT '事件日期（时间线排序依据）',
  `title`       VARCHAR(100) NOT NULL COMMENT '事件标题',
  `description` TEXT         NULL COMMENT '事件描述',
  `tag`         VARCHAR(32)  NULL COMMENT '标签，如 里程碑 / 赛事 / 日常',
  `photos`      TEXT         NULL COMMENT '图片 URL，换行分隔（/uploads/xxx）',
  `created_by`  BIGINT       NULL COMMENT '创建/最后编辑人',
  `deleted`     TINYINT      NOT NULL DEFAULT 0 COMMENT '逻辑删除',
  `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_culture_timeline_date` (`event_date`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='俱乐部文化时间线';

CREATE TABLE IF NOT EXISTS `dashboard_config` (
  `id`                 BIGINT  NOT NULL COMMENT '固定为 1，单行配置',
  `show_users`         TINYINT NOT NULL DEFAULT 1 COMMENT '显示注册球友指标',
  `show_games`         TINYINT NOT NULL DEFAULT 1,
  `show_matches`       TINYINT NOT NULL DEFAULT 1,
  `show_registrations` TINYINT NOT NULL DEFAULT 1,
  `show_last7`         TINYINT NOT NULL DEFAULT 1 COMMENT '显示近7日场次图',
  `show_rating`        TINYINT NOT NULL DEFAULT 1 COMMENT '显示ELO分布图',
  `create_time`        DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time`        DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='数据看板显示配置';

INSERT INTO `dashboard_config` (`id`)
SELECT 1 WHERE NOT EXISTS (SELECT 1 FROM `dashboard_config` WHERE `id` = 1);

CREATE TABLE IF NOT EXISTS `elo_bucket` (
  `id`          BIGINT      NOT NULL AUTO_INCREMENT,
  `label`       VARCHAR(32) NOT NULL COMMENT '展示标签，如 =1200 / 1200-1399',
  `min_rating`  INT         NULL COMMENT '下限（含），NULL=无下限',
  `max_rating`  INT         NULL COMMENT '上限（含），NULL=无上限',
  `sort`        INT         NOT NULL DEFAULT 0 COMMENT '展示顺序（越小越靠前）',
  `deleted`     TINYINT     NOT NULL DEFAULT 0,
  `create_time` DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_elo_bucket_sort` (`sort`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='ELO分布自定义分段';

INSERT INTO `elo_bucket` (`label`, `min_rating`, `max_rating`, `sort`)
SELECT '<1000', NULL, 999, 0 FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `elo_bucket` WHERE `label` = '<1000');
INSERT INTO `elo_bucket` (`label`, `min_rating`, `max_rating`, `sort`)
SELECT '1000-1199', 1000, 1199, 1 FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `elo_bucket` WHERE `label` = '1000-1199');
INSERT INTO `elo_bucket` (`label`, `min_rating`, `max_rating`, `sort`)
SELECT '1200-1399', 1200, 1399, 2 FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `elo_bucket` WHERE `label` = '1200-1399');
INSERT INTO `elo_bucket` (`label`, `min_rating`, `max_rating`, `sort`)
SELECT '≥1400', 1400, NULL, 3 FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `elo_bucket` WHERE `label` = '≥1400');
