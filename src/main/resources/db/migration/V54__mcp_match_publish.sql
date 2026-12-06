-- 赛事广场上架开关：MCP 抓到的线索先进「待审核」，管理员确认后才对外展示。
-- 新抓到的默认 0，历史线索同样默认 0（一律重审一遍，不把未核对的旧文直接放出去）。
ALTER TABLE `mcp_match`
    ADD COLUMN `published` TINYINT NOT NULL DEFAULT 0 COMMENT '0 待审核 1 已上架（赛事广场可见）' AFTER `source`,
    ADD KEY `idx_mcp_match_published_date` (`published`, `start_date`);
