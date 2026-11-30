-- 我的装备墙：登录用户按分类（球拍/球鞋/球线/手胶/球包等）维护自己的装备网格，
-- 可从装备库直接选择，也可以自定义上传图片与信息，数据落库
CREATE TABLE `user_gear_item` (
    `id`             BIGINT       NOT NULL AUTO_INCREMENT,
    `user_id`        BIGINT       NOT NULL COMMENT '所属用户 ID',
    `category`       VARCHAR(32)  NOT NULL COMMENT '分类：球拍/球鞋/球线/手胶/球包等',
    `name`           VARCHAR(100) NOT NULL COMMENT '装备名称',
    `brand`          VARCHAR(64)  NULL COMMENT '品牌',
    `model`          VARCHAR(100) NULL COMMENT '型号',
    `description`    TEXT         NULL COMMENT '装备简介/特点',
    `price`          VARCHAR(32)  NULL COMMENT '参考价格（自由文本）',
    `link`           VARCHAR(255) NULL COMMENT '参考链接（可选）',
    `photos`         TEXT         NULL COMMENT '图片 URL，换行分隔（/uploads/xxx）',
    `source`         VARCHAR(16)  NOT NULL DEFAULT 'custom' COMMENT '来源：library=装备库选择 / custom=自定义上传',
    `source_gear_id` BIGINT       NULL COMMENT '来源装备库条目 ID（source=library 时）',
    `sort`           INT          NOT NULL DEFAULT 0 COMMENT '同一分类内展示顺序（越小越靠前）',
    `deleted`        TINYINT      NOT NULL DEFAULT 0,
    `create_time`    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_user_category` (`user_id`, `category`, `sort`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='我的装备墙条目';
