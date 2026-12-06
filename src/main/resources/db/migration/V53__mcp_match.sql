-- MCP 赛事采集入库：badminton-scout 抓到的外部赛事通知。
-- 与 tournament 分开：这里只是「线索池」，没有报名/分组/赛程，也不接 ELO。
CREATE TABLE IF NOT EXISTS `mcp_match` (
    `id`          BIGINT       NOT NULL AUTO_INCREMENT,
    `name`        VARCHAR(128) NOT NULL COMMENT '赛事名称',
    `start_date`  DATE         DEFAULT NULL COMMENT '比赛开始日期',
    `place`       VARCHAR(128) DEFAULT NULL COMMENT '比赛地点',
    `deadline`    DATE         DEFAULT NULL COMMENT '报名截止日期',
    `fee`         VARCHAR(64)  DEFAULT NULL COMMENT '报名费文案',
    `organizer`   VARCHAR(128) DEFAULT NULL COMMENT '主办方',
    `link`        VARCHAR(512) DEFAULT NULL COMMENT '原文链接',
    `source`      VARCHAR(16)  DEFAULT NULL COMMENT '来源：wechat / web / mcp',
    `deleted`     TINYINT      NOT NULL DEFAULT 0 COMMENT '0 正常 1 已删除',
    `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_mcp_match_name_date` (`name`, `start_date`),
    KEY `idx_mcp_match_created` (`create_time`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='MCP 采集的赛事线索';
