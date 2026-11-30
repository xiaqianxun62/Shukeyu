-- 我的装备墙：用户自己的实拍图库，选图回填到头图或装备槽位
CREATE TABLE `user_gear_photo` (
    `id`          BIGINT       NOT NULL AUTO_INCREMENT,
    `user_id`     BIGINT       NOT NULL COMMENT '所属用户 ID',
    `url`         VARCHAR(500) NOT NULL COMMENT '图片 URL（/uploads/xxx）',
    `deleted`     TINYINT      NOT NULL DEFAULT 0,
    `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_user` (`user_id`, `create_time`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='我的装备实拍图库';
