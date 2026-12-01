-- V41 的种子默认值挡住了「首次读取从旧 Redis 迁移」的逻辑；
-- 删除种子行后，CultureInfoService.get() 首次调用会把用户之前在 Redis 里填写的文化配置迁入本表。
DELETE FROM `culture_info` WHERE `id` = 1;
