-- 球友装备展示：按分类（球拍/球鞋/球线/手胶/球包等）展示羽球装备，管理端自定义编辑，数据落库
CREATE TABLE `gear_item` (
    `id`          BIGINT       NOT NULL AUTO_INCREMENT,
    `category`    VARCHAR(32)  NOT NULL COMMENT '分类：球拍/球鞋/球线/手胶/球包等',
    `name`        VARCHAR(100) NOT NULL COMMENT '装备名称',
    `brand`       VARCHAR(64)  NULL COMMENT '品牌',
    `model`       VARCHAR(100) NULL COMMENT '型号',
    `description` TEXT         NULL COMMENT '装备简介/特点',
    `price`       VARCHAR(32)  NULL COMMENT '参考价格（自由文本，如 ¥800 左右）',
    `link`        VARCHAR(255) NULL COMMENT '参考链接（可选）',
    `photos`      TEXT         NULL COMMENT '图片 URL，换行分隔（/uploads/xxx）',
    `sort`        INT          NOT NULL DEFAULT 0 COMMENT '展示顺序（越小越靠前）',
    `enabled`     TINYINT      NOT NULL DEFAULT 1 COMMENT '1=展示',
    `created_by`  BIGINT       NULL,
    `deleted`     TINYINT      NOT NULL DEFAULT 0,
    `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_category` (`category`, `sort`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='球友装备展示条目';
