-- 俱乐部文化基础配置（区块标题/口号/介绍/价值观/照片）：单行配置，从 Redis 迁到数据库
CREATE TABLE `culture_info` (
    `id`          BIGINT       NOT NULL COMMENT '固定为 1，单行配置',
    `enabled`     TINYINT      NOT NULL DEFAULT 0 COMMENT '1=官网首页展示',
    `title`       VARCHAR(100) NOT NULL DEFAULT '数科羽俱乐部' COMMENT '俱乐部名称',
    `slogan`      VARCHAR(200) NOT NULL DEFAULT '' COMMENT '一句话口号',
    `intro`       TEXT         NULL COMMENT '俱乐部介绍（多行）',
    `values`      TEXT         NULL COMMENT '核心价值观（每行一条）',
    `photos`      TEXT         NULL COMMENT '活动照片 URL，换行分隔',
    `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='俱乐部文化基础配置';

-- 种子行：默认关闭展示，前端首次读取即拿到这一行
INSERT INTO `culture_info` (`id`, `enabled`, `title`, `slogan`, `intro`, `values`, `photos`)
VALUES (1, 0, '数科羽俱乐部', '', '', '', '');
