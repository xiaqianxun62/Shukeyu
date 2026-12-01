-- 装备库接官方商品目录（YONEX 等）后补三个字段
--
-- 此前 gear_item 只有「分类 / 名称 / 品牌 / 型号」，够手填不够导库：
--   - 商品代码是官方货号（如 AX100ZZYX），批量导入靠它判断「这条已经在库里了」，
--     也是同一款商品多张图合并成一条的依据；
--   - 系列（天斧 / 疾光 / 弓箭…）与产地是官网页面上最常被搜的两个维度，
--     拆成独立列才能筛选，塞进 description 里只能靠 LIKE 全文扫。
--
-- sku_code 只加普通索引不加唯一键：手工录入的历史条目没有货号（NULL），
-- 同款不同色的商品也可能共用货号，唯一性由 GearItemService 在应用层按「货号优先、
-- 名称+品牌兜底」判断——与 court 表的做法保持一致。
ALTER TABLE `gear_item`
    ADD COLUMN `sku_code`     VARCHAR(32) NULL COMMENT '商品代码/官方货号（批量导入去重键）' AFTER `model`,
    ADD COLUMN `series`       VARCHAR(32) NULL COMMENT '系列，如「天斧系列」' AFTER `sku_code`,
    ADD COLUMN `origin_place` VARCHAR(32) NULL COMMENT '产地，如「日本制造」' AFTER `price`,
    ADD INDEX `idx_gear_sku` (`sku_code`);
