-- shukeyu-net 核心域增量脚本：使用 IF NOT EXISTS，可与 Java 版 Flyway 已有表共存。
-- 仅覆盖本骨架用到的表；完整 48 个 Flyway 迁移仍以 Java 项目为准。

CREATE TABLE IF NOT EXISTS `user` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `account` VARCHAR(32) DEFAULT NULL,
  `name` VARCHAR(32) NOT NULL,
  `nickname` VARCHAR(32) DEFAULT NULL,
  `gender` TINYINT NOT NULL DEFAULT 0,
  `password_hash` VARCHAR(128) NOT NULL,
  `avatar` VARCHAR(500) DEFAULT NULL,
  `rating` INT NOT NULL DEFAULT 1200,
  `games_played` INT NOT NULL DEFAULT 0,
  `rating_singles` INT NOT NULL DEFAULT 1200,
  `singles_win` INT NOT NULL DEFAULT 0,
  `singles_loss` INT NOT NULL DEFAULT 0,
  `singles_played` INT NOT NULL DEFAULT 0,
  `rating_doubles` INT NOT NULL DEFAULT 1200,
  `doubles_win` INT NOT NULL DEFAULT 0,
  `doubles_loss` INT NOT NULL DEFAULT 0,
  `doubles_played` INT NOT NULL DEFAULT 0,
  `rating_mixed` INT NOT NULL DEFAULT 1200,
  `mixed_win` INT NOT NULL DEFAULT 0,
  `mixed_loss` INT NOT NULL DEFAULT 0,
  `mixed_played` INT NOT NULL DEFAULT 0,
  `is_verified` TINYINT NOT NULL DEFAULT 0,
  `name_display` TINYINT NOT NULL DEFAULT 1,
  `deleted` TINYINT NOT NULL DEFAULT 0,
  `create_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_net_account` (`account`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `role` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `code` VARCHAR(32) NOT NULL,
  `name` VARCHAR(32) NOT NULL,
  `sort` INT NOT NULL DEFAULT 0,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_net_role_code` (`code`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `permission` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `code` VARCHAR(64) NOT NULL,
  `name` VARCHAR(64) NOT NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_net_permission_code` (`code`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `user_role` (
  `user_id` BIGINT NOT NULL,
  `role_id` BIGINT NOT NULL,
  PRIMARY KEY (`user_id`, `role_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `role_permission` (
  `role_id` BIGINT NOT NULL,
  `permission_id` BIGINT NOT NULL,
  PRIMARY KEY (`role_id`, `permission_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `gear_item` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `category` VARCHAR(32) NOT NULL,
  `name` VARCHAR(100) NOT NULL,
  `brand` VARCHAR(64) DEFAULT NULL,
  `model` VARCHAR(100) DEFAULT NULL,
  `description` TEXT DEFAULT NULL,
  `price` VARCHAR(32) DEFAULT NULL,
  `link` VARCHAR(255) DEFAULT NULL,
  `photos` TEXT DEFAULT NULL,
  `sort` INT NOT NULL DEFAULT 0,
  `tile_size` VARCHAR(8) NOT NULL DEFAULT '1x1',
  `enabled` TINYINT NOT NULL DEFAULT 1,
  `deleted` TINYINT NOT NULL DEFAULT 0,
  `create_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_gear_category` (`category`, `sort`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `user_gear_item` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `user_id` BIGINT NOT NULL,
  `category` VARCHAR(32) NOT NULL,
  `name` VARCHAR(100) NOT NULL,
  `brand` VARCHAR(64) DEFAULT NULL,
  `model` VARCHAR(100) DEFAULT NULL,
  `description` TEXT DEFAULT NULL,
  `price` VARCHAR(32) DEFAULT NULL,
  `link` VARCHAR(255) DEFAULT NULL,
  `photos` TEXT DEFAULT NULL,
  `source` VARCHAR(16) NOT NULL DEFAULT 'custom',
  `source_gear_id` BIGINT DEFAULT NULL,
  `sort` INT NOT NULL DEFAULT 0,
  `deleted` TINYINT NOT NULL DEFAULT 0,
  `create_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_user_gear` (`user_id`, `category`, `sort`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `user_gear_photo` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `user_id` BIGINT NOT NULL,
  `url` VARCHAR(500) NOT NULL,
  `deleted` TINYINT NOT NULL DEFAULT 0,
  `create_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_photo_user` (`user_id`, `create_time`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `game` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `title` VARCHAR(64) NOT NULL,
  `location` VARCHAR(128) DEFAULT NULL,
  `play_date` DATE DEFAULT NULL,
  `start_time` TIME DEFAULT NULL,
  `end_time` TIME DEFAULT NULL,
  `max_players` INT NOT NULL DEFAULT 12,
  `status` TINYINT NOT NULL DEFAULT 0,
  `creator_id` BIGINT NOT NULL,
  `deleted` TINYINT NOT NULL DEFAULT 0,
  `create_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_game_date` (`play_date`, `status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `registration` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `game_id` BIGINT NOT NULL,
  `user_id` BIGINT NOT NULL,
  `gender` TINYINT NOT NULL,
  `rating` INT NOT NULL,
  `deleted` TINYINT NOT NULL DEFAULT 0,
  `create_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_net_game_user` (`game_id`, `user_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `match_game` (
  `id` BIGINT NOT NULL AUTO_INCREMENT,
  `game_id` BIGINT NOT NULL,
  `format` TINYINT NOT NULL,
  `team_a` VARCHAR(64) NOT NULL,
  `team_b` VARCHAR(64) NOT NULL,
  `score_a` INT NOT NULL DEFAULT 0,
  `score_b` INT NOT NULL DEFAULT 0,
  `winner` TINYINT NOT NULL DEFAULT 0,
  `settle_status` TINYINT NOT NULL DEFAULT 0,
  `deleted` TINYINT NOT NULL DEFAULT 0,
  `create_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_match_game` (`game_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
