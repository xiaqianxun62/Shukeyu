-- 俱乐部文化时间线：从 Redis 配置迁到数据库，支持条目自定义编辑（日期/标题/描述/标签/图片）
CREATE TABLE `culture_timeline` (
    `id`          BIGINT       NOT NULL AUTO_INCREMENT,
    `event_date`  DATE         NOT NULL COMMENT '事件日期（时间线排序依据）',
    `title`       VARCHAR(100) NOT NULL COMMENT '事件标题',
    `description` TEXT         NULL     COMMENT '事件描述',
    `tag`         VARCHAR(32)  NULL     COMMENT '标签，如 里程碑 / 赛事 / 日常',
    `photos`      TEXT         NULL     COMMENT '图片 URL，换行分隔（/uploads/xxx）',
    `created_by`  BIGINT       NULL     COMMENT '创建/最后编辑人',
    `deleted`     TINYINT      NOT NULL DEFAULT 0 COMMENT '逻辑删除',
    `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_event_date` (`event_date`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='俱乐部文化时间线';
