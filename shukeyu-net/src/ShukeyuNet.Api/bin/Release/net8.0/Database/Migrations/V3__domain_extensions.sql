-- 业务域扩展：对齐 Java V5/V6/V13/V15/V16/V18/V19/V20/V21/V22/V24/V26/V28/V30/V32/V34/V36。
-- 使用 IF NOT EXISTS 与 Java Flyway 已有库共存；全新 .NET 库也能独立建出全部结构。

ALTER TABLE `game`
  ADD COLUMN IF NOT EXISTS `mode`        TINYINT NOT NULL DEFAULT 0 COMMENT '0预报名 1现场报名' AFTER `title`,
  ADD COLUMN IF NOT EXISTS `court_count` INT NOT NULL DEFAULT 2 COMMENT '场地数量' AFTER `max_players`,
  ADD COLUMN IF NOT EXISTS `scheme_id`   TINYINT DEFAULT NULL COMMENT '编排方案 1-8' AFTER `status`,
  ADD COLUMN IF NOT EXISTS `cover`       VARCHAR(255) DEFAULT NULL COMMENT '球局封面图 URL',
  ADD COLUMN IF NOT EXISTS `remark`      VARCHAR(500) DEFAULT NULL COMMENT '球局备注' AFTER `location`,
  ADD COLUMN IF NOT EXISTS `hidden`      TINYINT NOT NULL DEFAULT 0 COMMENT '1=已隐藏',
  ADD COLUMN IF NOT EXISTS `is_verified` TINYINT NOT NULL DEFAULT 0 COMMENT '1=仅认证用户可见',
  ADD COLUMN IF NOT EXISTS `court_id`    BIGINT DEFAULT NULL COMMENT '关联球场字典';

ALTER TABLE `match_game`
  ADD COLUMN IF NOT EXISTS `round_no`    INT NOT NULL DEFAULT 0 COMMENT '所属轮次',
  ADD COLUMN IF NOT EXISTS `court`       INT NOT NULL DEFAULT 0 COMMENT '场地号',
  ADD COLUMN IF NOT EXISTS `settle_time` DATETIME DEFAULT NULL COMMENT '结算时间',
  ADD COLUMN IF NOT EXISTS `referee_id`  BIGINT DEFAULT NULL COMMENT '首次计分人',
  ADD COLUMN IF NOT EXISTS `update_time` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP;

CREATE TABLE IF NOT EXISTS `court` (
  `id`          BIGINT        NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `name`        VARCHAR(64)   NOT NULL COMMENT '球场名称（唯一）',
  `address`     VARCHAR(255)  DEFAULT NULL,
  `lat`         DECIMAL(10,7) DEFAULT NULL,
  `lng`         DECIMAL(10,7) DEFAULT NULL,
  `sort`        INT           NOT NULL DEFAULT 0,
  `enabled`     TINYINT       NOT NULL DEFAULT 1,
  `delete_flag` TINYINT       NOT NULL DEFAULT 0,
  `create_time` DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  UNIQUE KEY `uk_net_court_name` (`name`),
  KEY `idx_net_court_enabled` (`enabled`, `sort`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='球场场地字典';

INSERT INTO `court` (`name`, `address`, `sort`)
SELECT '健康城羽毛球馆', 'XX市XX区健康城体育中心', 1 FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `court` WHERE `name` = '健康城羽毛球馆');
INSERT INTO `court` (`name`, `address`, `sort`)
SELECT '奥体中心羽毛球馆', 'XX市XX区奥体中心', 2 FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `court` WHERE `name` = '奥体中心羽毛球馆');
INSERT INTO `court` (`name`, `address`, `sort`)
SELECT '全民健身中心', 'XX市XX区全民健身中心', 3 FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `court` WHERE `name` = '全民健身中心');

CREATE TABLE IF NOT EXISTS `verification_question` (
  `id`          BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `question`    VARCHAR(500) NOT NULL COMMENT '问题文本',
  `answer`      VARCHAR(500) NOT NULL COMMENT '正确答案；多个答案用 | 分隔',
  `enabled`     TINYINT      NOT NULL DEFAULT 1,
  `deleted`     TINYINT      NOT NULL DEFAULT 0,
  `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  KEY `idx_net_verify_enabled` (`enabled`, `deleted`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='身份校验问题库';

INSERT INTO `verification_question` (`question`, `answer`)
SELECT '千巽是谁？（格式：非真名，仅花名）', '仙桃|xxt|XXT|张千巽' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM `verification_question` WHERE `question` = '千巽是谁？（格式：非真名，仅花名）');

CREATE TABLE IF NOT EXISTS `visit_log` (
  `id`          BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `ip`          VARCHAR(64)  NOT NULL DEFAULT '',
  `user_id`     BIGINT       DEFAULT NULL,
  `method`      VARCHAR(8)   NOT NULL DEFAULT 'GET',
  `path`        VARCHAR(255) NOT NULL DEFAULT '',
  `user_agent`  VARCHAR(500) NOT NULL DEFAULT '',
  `referer`     VARCHAR(500) NOT NULL DEFAULT '',
  `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  KEY `idx_net_visit_time` (`create_time`),
  KEY `idx_net_visit_ip` (`ip`),
  KEY `idx_net_visit_user` (`user_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='浏览访问日志';

CREATE TABLE IF NOT EXISTS `rating_history` (
  `id`            BIGINT       NOT NULL AUTO_INCREMENT,
  `user_id`       BIGINT       NOT NULL,
  `match_id`      BIGINT       NOT NULL,
  `rating_before` INT          NOT NULL,
  `rating_after`  INT          NOT NULL,
  `delta`         INT          NOT NULL,
  `k_factor`      INT          NOT NULL,
  `expected`      DECIMAL(5,4) NOT NULL,
  `margin_delta`  INT          NOT NULL DEFAULT 0,
  `gender_adjust` DECIMAL(6,2) NOT NULL DEFAULT 0.00,
  `category`      TINYINT      NOT NULL DEFAULT 1,
  `deleted`       TINYINT      NOT NULL DEFAULT 0,
  `create_time`   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_rating_user` (`user_id`),
  KEY `idx_net_rating_match` (`match_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='ELO 积分流水';

CREATE TABLE IF NOT EXISTS `match_score_log` (
  `id`           BIGINT   NOT NULL AUTO_INCREMENT,
  `match_id`     BIGINT   NOT NULL,
  `game_id`      BIGINT   NOT NULL,
  `operator_id`  BIGINT   NOT NULL,
  `action`       TINYINT  NOT NULL DEFAULT 1 COMMENT '1首次计分 2修改比分',
  `score_a`      INT      NOT NULL,
  `score_b`      INT      NOT NULL,
  `prev_score_a` INT      DEFAULT NULL,
  `prev_score_b` INT      DEFAULT NULL,
  `create_time`  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_net_score_match` (`match_id`),
  KEY `idx_net_score_game` (`game_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='计分日志';

CREATE TABLE IF NOT EXISTS `tournament` (
  `id`                BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `title`             VARCHAR(64)  NOT NULL,
  `location`          VARCHAR(255) DEFAULT NULL,
  `court_id`          BIGINT       DEFAULT NULL,
  `play_date`         DATE         DEFAULT NULL,
  `remark`            VARCHAR(500) DEFAULT NULL,
  `format_list`       VARCHAR(32)  NOT NULL DEFAULT '1,2,3,4',
  `group_size`        INT          NOT NULL DEFAULT 4,
  `advance_per_group` INT          NOT NULL DEFAULT 1,
  `max_entries`       INT          NOT NULL DEFAULT 64,
  `group_rounds`      INT          NOT NULL DEFAULT 0,
  `knockout_rounds`   INT          NOT NULL DEFAULT 0,
  `status`            TINYINT      NOT NULL DEFAULT 0,
  `champion_entry_id` BIGINT       DEFAULT NULL,
  `runner_up_entry_id` BIGINT      DEFAULT NULL,
  `third_entry_id`    BIGINT       DEFAULT NULL,
  `fourth_entry_id`   BIGINT       DEFAULT NULL,
  `creator_id`        BIGINT       NOT NULL,
  `deleted`           TINYINT      NOT NULL DEFAULT 0,
  `create_time`       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time`       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  KEY `idx_net_tour_status` (`status`, `play_date`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='大型比赛赛事主体';

CREATE TABLE IF NOT EXISTS `tournament_entry` (
  `id`               BIGINT       NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `tournament_id`    BIGINT       NOT NULL,
  `format`           TINYINT      NOT NULL,
  `user_id`          BIGINT       NOT NULL,
  `partner_id`       BIGINT       DEFAULT NULL,
  `contact`          VARCHAR(32)  DEFAULT NULL,
  `seed_no`          INT          DEFAULT NULL,
  `group_id`         BIGINT       DEFAULT NULL,
  `group_no`         VARCHAR(8)   DEFAULT NULL,
  `group_win`        INT          NOT NULL DEFAULT 0,
  `group_loss`       INT          NOT NULL DEFAULT 0,
  `group_point_diff` INT          NOT NULL DEFAULT 0,
  `group_rank`       INT          DEFAULT NULL,
  `advance`          TINYINT      NOT NULL DEFAULT 0,
  `status`           TINYINT      NOT NULL DEFAULT 0,
  `eliminated_stage` TINYINT      DEFAULT NULL,
  `final_rank`       INT          DEFAULT NULL,
  `active_marker`    BIGINT       DEFAULT 1,
  `deleted`          TINYINT      NOT NULL DEFAULT 0,
  `create_time`      DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time`      DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  KEY `idx_net_entry_tournament` (`tournament_id`, `format`, `status`),
  KEY `idx_net_entry_group` (`group_id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='比赛参赛单位';

CREATE TABLE IF NOT EXISTS `tournament_group` (
  `id`            BIGINT      NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `tournament_id` BIGINT      NOT NULL,
  `format`        TINYINT     NOT NULL,
  `group_no`      VARCHAR(8)  NOT NULL,
  `seq`           INT         NOT NULL,
  `entry_count`   INT         NOT NULL DEFAULT 0,
  `status`        TINYINT     NOT NULL DEFAULT 0,
  `create_time`   DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time`   DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  UNIQUE KEY `uk_net_tour_group` (`tournament_id`, `format`, `group_no`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='比赛小组';

CREATE TABLE IF NOT EXISTS `tournament_match` (
  `id`          BIGINT      NOT NULL AUTO_INCREMENT PRIMARY KEY,
  `tournament_id` BIGINT    NOT NULL,
  `format`      TINYINT     NOT NULL,
  `group_id`    BIGINT      DEFAULT NULL,
  `stage`       TINYINT     NOT NULL,
  `round_no`    INT         NOT NULL DEFAULT 1,
  `round_size`  INT         NOT NULL DEFAULT 0,
  `match_no`    INT         NOT NULL DEFAULT 1,
  `court`       INT         DEFAULT NULL,
  `team_a`      BIGINT      DEFAULT NULL,
  `team_b`      BIGINT      DEFAULT NULL,
  `winner`      TINYINT     NOT NULL DEFAULT 0,
  `score_a`     SMALLINT    DEFAULT NULL,
  `score_b`     SMALLINT    DEFAULT NULL,
  `referee_id`  BIGINT      DEFAULT NULL,
  `create_time` DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `update_time` DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  KEY `idx_net_tour_match_round` (`tournament_id`, `format`, `stage`, `round_no`),
  KEY `idx_net_tour_match_group` (`group_id`, `round_no`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='比赛对阵';

-- RBAC 种子：补齐 Java V32 的全部权限码，并对 ADMIN 全量授权。
INSERT INTO `role` (`code`, `name`, `sort`)
SELECT 'MEMBER', '普通社员', 0 FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `role` WHERE `code` = 'MEMBER');
INSERT INTO `role` (`code`, `name`, `sort`)
SELECT 'OFFICER', '社团干事', 1 FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `role` WHERE `code` = 'OFFICER');
INSERT INTO `role` (`code`, `name`, `sort`)
SELECT 'PRESIDENT', '社团社长', 2 FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `role` WHERE `code` = 'PRESIDENT');
INSERT INTO `role` (`code`, `name`, `sort`)
SELECT 'ADMIN', '系统管理员', 3 FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `role` WHERE `code` = 'ADMIN');

INSERT INTO `permission` (`code`, `name`)
SELECT 'game:manage', '球局管理' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'game:manage');
INSERT INTO `permission` (`code`, `name`)
SELECT 'rotation:manage', '轮排管理' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'rotation:manage');
INSERT INTO `permission` (`code`, `name`)
SELECT 'tournament:manage', '赛事管理' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'tournament:manage');
INSERT INTO `permission` (`code`, `name`)
SELECT 'court:manage', '场地字典维护' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'court:manage');
INSERT INTO `permission` (`code`, `name`)
SELECT 'settings:manage', '站点配置' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'settings:manage');
INSERT INTO `permission` (`code`, `name`)
SELECT 'user:manage', '用户与角色分配' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'user:manage');
INSERT INTO `permission` (`code`, `name`)
SELECT 'verify:manage', 'SHUKE 认证与题库管理' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'verify:manage');
INSERT INTO `permission` (`code`, `name`)
SELECT 'log:view', '访问日志查看' FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `permission` WHERE `code` = 'log:view');

INSERT INTO `role_permission` (`role_id`, `permission_id`)
SELECT r.id, p.id FROM `role` r JOIN `permission` p
WHERE r.code = 'OFFICER' AND p.code IN ('game:manage', 'rotation:manage', 'tournament:manage')
  AND NOT EXISTS (SELECT 1 FROM `role_permission` rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);
INSERT INTO `role_permission` (`role_id`, `permission_id`)
SELECT r.id, p.id FROM `role` r JOIN `permission` p
WHERE r.code = 'PRESIDENT' AND p.code IN ('game:manage', 'rotation:manage', 'tournament:manage', 'user:manage', 'verify:manage')
  AND NOT EXISTS (SELECT 1 FROM `role_permission` rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);
INSERT INTO `role_permission` (`role_id`, `permission_id`)
SELECT r.id, p.id FROM `role` r JOIN `permission` p
WHERE r.code = 'ADMIN'
  AND NOT EXISTS (SELECT 1 FROM `role_permission` rp WHERE rp.role_id = r.id AND rp.permission_id = p.id);
