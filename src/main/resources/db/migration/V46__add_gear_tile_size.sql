-- 装备展示便当盒布局：管理端选择卡片尺寸（1x1 普通格 / 2x1 宽格 / 2x2 主推锚点格）
ALTER TABLE `gear_item`
    ADD COLUMN `tile_size` VARCHAR(8) NOT NULL DEFAULT '1x1' COMMENT '便当盒卡片尺寸：1x1/2x1/2x2' AFTER `sort`;
