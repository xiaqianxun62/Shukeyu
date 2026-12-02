-- 与 Java 后端 V51/V52 对齐：球场预定、会费与球局分摊、操作审计。
-- 全部使用幂等写法，便于与 Java 共用同一个数据库。

-- Java V51 可能已经加过这些列，先探测再执行，保证与 Java 共用库时不报错
SET @need_court_cols = (SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'court'
      AND COLUMN_NAME IN ('open_time','close_time','slot_minutes','booking_enabled','booking_days_ahead')) = 0;
SET @sql = IF(@need_court_cols,
    'ALTER TABLE `court`
        ADD COLUMN `open_time` TIME NOT NULL DEFAULT ''08:00:00'' COMMENT ''开放开始时间'',
        ADD COLUMN `close_time` TIME NOT NULL DEFAULT ''22:00:00'' COMMENT ''开放结束时间'',
        ADD COLUMN `slot_minutes` INT NOT NULL DEFAULT 60 COMMENT ''每个时段时长（分钟）'',
        ADD COLUMN `booking_enabled` TINYINT NOT NULL DEFAULT 1 COMMENT ''是否开放预定'',
        ADD COLUMN `booking_days_ahead` INT NOT NULL DEFAULT 7 COMMENT ''可提前预定的天数''',
    'SELECT 1');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

CREATE TABLE IF NOT EXISTS `court_booking` (
    `id`            BIGINT       NOT NULL AUTO_INCREMENT,
    `court_id`      BIGINT       NOT NULL COMMENT '球场 ID',
    `user_id`       BIGINT       NOT NULL COMMENT '预定人',
    `booking_date`  DATE         NOT NULL COMMENT '预定日期',
    `start_time`    TIME         NOT NULL COMMENT '开始时间',
    `end_time`      TIME         NOT NULL COMMENT '结束时间',
    `contact`       VARCHAR(32)  DEFAULT NULL COMMENT '联系方式',
    `remark`        VARCHAR(100) DEFAULT NULL COMMENT '备注',
    `deleted`       TINYINT      NOT NULL DEFAULT 0 COMMENT '0 有效 1 已取消',
    `active_marker` BIGINT       GENERATED ALWAYS AS (CASE WHEN `deleted` = 0 THEN 1 ELSE NULL END) STORED,
    `create_time`   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_net_court_slot_active` (`court_id`, `booking_date`, `start_time`, `active_marker`),
    KEY `idx_net_booking_court_date` (`court_id`, `booking_date`),
    KEY `idx_net_booking_user_date` (`user_id`, `booking_date`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='球场预定';

INSERT INTO `permission` (`code`, `name`)
SELECT 'fee:manage', '会费与活动分摊（创建账单、确认收款）' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'fee:manage');

INSERT INTO `role_permission` (`role_id`, `permission_id`)
SELECT r.id, p.id FROM `role` r JOIN `permission` p
WHERE r.code IN ('PRESIDENT', 'ADMIN') AND p.code = 'fee:manage'
  AND NOT EXISTS (SELECT 1 FROM `role_permission` rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);

CREATE TABLE IF NOT EXISTS `fee_plan` (
    `id`           BIGINT        NOT NULL AUTO_INCREMENT,
    `name`         VARCHAR(64)   NOT NULL COMMENT '会费名称',
    `amount`       DECIMAL(10,2) NOT NULL COMMENT '每人应缴金额',
    `period_start` DATE          NOT NULL COMMENT '会费周期开始',
    `period_end`   DATE          NOT NULL COMMENT '会费周期结束',
    `remark`       VARCHAR(100)  DEFAULT NULL COMMENT '说明',
    `enabled`      TINYINT       NOT NULL DEFAULT 1 COMMENT '1 启用 0 停用',
    `deleted`      TINYINT       NOT NULL DEFAULT 0 COMMENT '0 正常 1 已删除',
    `create_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_net_fee_plan_enabled` (`enabled`, `period_start`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='会费方案';

CREATE TABLE IF NOT EXISTS `fee_record` (
    `id`           BIGINT        NOT NULL AUTO_INCREMENT,
    `user_id`      BIGINT        NOT NULL COMMENT '应缴人',
    `category`     VARCHAR(8)    NOT NULL COMMENT 'DUES 会费 / GAME 球局分摊',
    `plan_id`      BIGINT        DEFAULT NULL COMMENT '会费方案 ID',
    `game_id`      BIGINT        DEFAULT NULL COMMENT '球局 ID',
    `title`        VARCHAR(64)   NOT NULL COMMENT '建单时的标题快照',
    `amount`       DECIMAL(10,2) NOT NULL COMMENT '应缴金额',
    `status`       TINYINT       NOT NULL DEFAULT 0 COMMENT '0 未缴 1 已缴',
    `paid_method`  VARCHAR(16)   DEFAULT NULL COMMENT '收款方式',
    `paid_time`    DATETIME      DEFAULT NULL COMMENT '确认收款时间',
    `operator_id`  BIGINT        DEFAULT NULL COMMENT '确认收款的操作人',
    `remark`       VARCHAR(100)  DEFAULT NULL COMMENT '备注',
    `deleted`      TINYINT       NOT NULL DEFAULT 0 COMMENT '0 正常 1 作废',
    `create_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_net_fee_user_plan` (`user_id`, `plan_id`),
    UNIQUE KEY `uk_net_fee_user_game` (`user_id`, `game_id`),
    KEY `idx_net_fee_status` (`status`, `category`),
    KEY `idx_net_fee_user` (`user_id`, `status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='会费与活动分摊账单';

CREATE TABLE IF NOT EXISTS `operation_log` (
    `id`            BIGINT        NOT NULL AUTO_INCREMENT,
    `user_id`       BIGINT        DEFAULT NULL COMMENT '操作人',
    `module`        VARCHAR(64)   NOT NULL COMMENT '模块',
    `operation`     VARCHAR(128)  NOT NULL COMMENT '操作摘要',
    `method`        VARCHAR(16)   NOT NULL COMMENT 'HTTP 方法',
    `path`          VARCHAR(255)  NOT NULL COMMENT '请求路径',
    `parameters`    TEXT          DEFAULT NULL COMMENT '请求参数（已脱敏）',
    `result`        TEXT          DEFAULT NULL COMMENT '返回结果摘要',
    `success`       TINYINT       NOT NULL DEFAULT 1 COMMENT '1 成功 0 失败',
    `error_message` VARCHAR(500)  DEFAULT NULL COMMENT '错误信息',
    `ip`            VARCHAR(64)   DEFAULT NULL COMMENT '来源 IP',
    `duration_ms`   BIGINT        NOT NULL DEFAULT 0 COMMENT '耗时毫秒',
    `create_time`   DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_net_operation_log_time` (`create_time`),
    KEY `idx_net_operation_log_user` (`user_id`, `create_time`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='操作审计日志';
