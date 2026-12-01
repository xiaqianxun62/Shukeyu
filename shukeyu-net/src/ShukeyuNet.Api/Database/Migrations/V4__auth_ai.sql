-- 认证外围与 AI 会话域：对齐 Java V2/V37/V38。

ALTER TABLE `user`
  ADD COLUMN IF NOT EXISTS `wx_openid` VARCHAR(64) DEFAULT NULL COMMENT '微信 openid',
  ADD COLUMN IF NOT EXISTS `win_count` INT NOT NULL DEFAULT 0 COMMENT '综合胜场',
  ADD COLUMN IF NOT EXISTS `loss_count` INT NOT NULL DEFAULT 0 COMMENT '综合负场';

ALTER TABLE `user` MODIFY COLUMN `password_hash` VARCHAR(128) NULL COMMENT '微信用户可为空';

CREATE UNIQUE INDEX IF NOT EXISTS `idx_net_user_wx_openid` ON `user` (`wx_openid`);

CREATE TABLE IF NOT EXISTS `ai_conversation` (
  `id`              BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `user_id`         BIGINT       NOT NULL,
  `title`           VARCHAR(64)  NOT NULL,
  `message_count`   INT          NOT NULL DEFAULT 0,
  `last_message_at` DATETIME     DEFAULT NULL,
  `deleted`         TINYINT      NOT NULL DEFAULT 0,
  `create_time`     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time`     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  KEY `idx_net_ai_conv_user` (`user_id`, `deleted`, `last_message_at`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='AI 会话';

CREATE TABLE IF NOT EXISTS `ai_message` (
  `id`             BIGINT      NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `conversation_id` BIGINT     NOT NULL,
  `user_id`        BIGINT      NOT NULL,
  `role`           VARCHAR(16) NOT NULL COMMENT 'USER / ASSISTANT',
  `content`        MEDIUMTEXT  NOT NULL,
  `citations`      TEXT        DEFAULT NULL,
  `tools`          VARCHAR(128) DEFAULT NULL,
  `total_tokens`   INT         NOT NULL DEFAULT 0,
  `latency_ms`     INT         NOT NULL DEFAULT 0,
  `create_time`    DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY `idx_net_ai_msg_conv` (`conversation_id`, `id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='AI 消息';

CREATE TABLE IF NOT EXISTS `ai_usage_log` (
  `id`                BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `user_id`           BIGINT       DEFAULT NULL,
  `scene`             VARCHAR(32)  NOT NULL,
  `provider`          VARCHAR(32)  DEFAULT NULL,
  `model`             VARCHAR(64)  DEFAULT NULL,
  `prompt_tokens`     INT          NOT NULL DEFAULT 0,
  `completion_tokens` INT          NOT NULL DEFAULT 0,
  `total_tokens`      INT          NOT NULL DEFAULT 0,
  `latency_ms`        INT          NOT NULL DEFAULT 0,
  `success`           TINYINT      NOT NULL DEFAULT 1,
  `error_type`        VARCHAR(64)  DEFAULT NULL,
  `create_time`       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY `idx_net_ai_usage_user` (`user_id`, `create_time`),
  KEY `idx_net_ai_usage_scene` (`scene`, `create_time`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='AI 用量日志';
