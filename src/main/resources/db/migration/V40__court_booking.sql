-- ============================================================
-- 球场预定
--
-- 背景：一个俱乐部管理好几片球场，此前 court 只是「发布球局时选一个场地」的字典，
-- 没有开放时段、没有时段粒度、没有占用关系，线下还要用微信群接龙约场。
--
-- 这张表把「哪片场、哪天的哪个时段、被谁占了」变成可查询的事实，
-- 并提供与球局无关的独立预定入口（日常约场不必先发起一个球局）。
--
-- 时段口径由 court.open_time / close_time / slot_minutes 决定，
-- 预定行只存算出来的起止时间：历史行不随场地配置变更而漂移。
-- ============================================================

ALTER TABLE `court`
    ADD COLUMN `open_time`         TIME    NOT NULL DEFAULT '08:00:00' COMMENT '开放开始时间' AFTER `enabled`,
    ADD COLUMN `close_time`        TIME    NOT NULL DEFAULT '22:00:00' COMMENT '开放结束时间' AFTER `open_time`,
    ADD COLUMN `slot_minutes`      INT     NOT NULL DEFAULT 60 COMMENT '每个时段时长（分钟）' AFTER `close_time`,
    ADD COLUMN `booking_enabled`   TINYINT NOT NULL DEFAULT 1 COMMENT '是否开放预定 1 开放 0 不开放' AFTER `slot_minutes`,
    ADD COLUMN `booking_days_ahead` INT    NOT NULL DEFAULT 7 COMMENT '可提前预定的天数' AFTER `booking_enabled`;

CREATE TABLE `court_booking` (
    `id`            BIGINT       NOT NULL AUTO_INCREMENT COMMENT '主键',
    `court_id`      BIGINT       NOT NULL COMMENT '球场 ID（court.id）',
    `user_id`       BIGINT       NOT NULL COMMENT '预定人',
    `booking_date`  DATE         NOT NULL COMMENT '预定日期',
    `start_time`    TIME         NOT NULL COMMENT '开始时间',
    `end_time`      TIME         NOT NULL COMMENT '结束时间',
    `contact`       VARCHAR(32)  DEFAULT NULL COMMENT '联系方式（手机号/微信，便于临时协调）',
    `remark`        VARCHAR(100) DEFAULT NULL COMMENT '备注（人数、用途等）',
    `deleted`       TINYINT      NOT NULL DEFAULT 0 COMMENT '0 有效 1 已取消',
    -- 取消后要能重新被预定，所以唯一性不能直接建在 (court, date, start) 上：
    -- active_marker 在有效行恒为 1、取消后为 NULL，NULL 不参与唯一比较，
    -- 于是「同场同日同时段只允许一条有效预定」由数据库兜底，并发下单也只会有一个人成功。
    -- 与 registration（V10）同一套做法。
    `active_marker` BIGINT       GENERATED ALWAYS AS (CASE WHEN `deleted` = 0 THEN 1 ELSE NULL END) STORED,
    `create_time`   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_court_slot_active` (`court_id`, `booking_date`, `start_time`, `active_marker`),
    KEY `idx_booking_court_date` (`court_id`, `booking_date`),
    KEY `idx_booking_user_date` (`user_id`, `booking_date`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='球场预定';
