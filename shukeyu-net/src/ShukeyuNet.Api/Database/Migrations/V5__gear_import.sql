-- 装备批量导入字段：对齐 Java V49，使用 IF NOT EXISTS 与 Java Flyway 已有库共存。

ALTER TABLE `gear_item`
  ADD COLUMN IF NOT EXISTS `sku_code`     VARCHAR(32)  DEFAULT NULL COMMENT '商品代码/官方货号（批量导入去重键）' AFTER `model`,
  ADD COLUMN IF NOT EXISTS `series`       VARCHAR(64)  DEFAULT NULL COMMENT '系列，如「天斧系列」' AFTER `sku_code`,
  ADD COLUMN IF NOT EXISTS `origin_place` VARCHAR(64)  DEFAULT NULL COMMENT '产地' AFTER `series`;

CREATE INDEX IF NOT EXISTS `idx_net_gear_sku` ON `gear_item` (`sku_code`);
