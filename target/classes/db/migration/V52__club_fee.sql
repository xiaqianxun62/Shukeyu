-- ============================================================
-- 俱乐部账本：会费与球局 AA 分摊
--
-- 为什么不再是「群里发红包 + Excel 记账」：
--   1) 谁交了、谁欠着，必须有一份权威清单，学期末评优和年审都要用；
--   2) 一场球的场地费按人数分摊，人均金额要随报名人数变化，人工算容易出错；
--   3) 收款人往往是社长/财务，需要留痕（谁确认的、什么时候、什么方式）。
--
-- 设计要点：
--   - 一个账本两张单：category = DUES（会费）/ GAME（球局分摊），
--     都落在 fee_record，欠费名单一次查完，不用跨表拼；
--   - title 是建单时的快照：方案改名或球局改标题，历史账单仍是当时那句话；
--   - 不接支付：钱走线下转账/现金，系统只记「应收、已收、谁确认」，规避资金合规风险；
--   - 唯一键利用「NULL 不参与唯一比较」：会费单 game_id 为 NULL、活动单 plan_id 为 NULL，
--     两条唯一键各管一类，天然不会互相干扰。
-- ============================================================

-- 财务权限：社长与系统管理员可以收费、确认收款、按球局分摊
INSERT INTO `permission` (`code`, `name`)
VALUES ('fee:manage', '会费与活动分摊（创建账单、确认收款）');

INSERT INTO `role_permission` (`role_id`, `permission_id`)
SELECT r.id, p.id FROM `role` r JOIN `permission` p
WHERE r.code IN ('PRESIDENT', 'ADMIN') AND p.code = 'fee:manage';

CREATE TABLE `fee_plan` (
    `id`           BIGINT        NOT NULL AUTO_INCREMENT,
    `name`         VARCHAR(64)   NOT NULL COMMENT '会费名称，如「2027 春季会费」',
    `amount`       DECIMAL(10,2) NOT NULL COMMENT '每人应缴金额（元）',
    `period_start` DATE          NOT NULL COMMENT '会费周期开始',
    `period_end`   DATE          NOT NULL COMMENT '会费周期结束',
    `remark`       VARCHAR(100)  DEFAULT NULL COMMENT '说明：包含场地费/教练费等',
    `enabled`      TINYINT       NOT NULL DEFAULT 1 COMMENT '1 启用 0 停用（停用后不再生成新账单）',
    `deleted`      TINYINT       NOT NULL DEFAULT 0 COMMENT '0 正常 1 已删除',
    `create_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_fee_plan_enabled` (`enabled`, `period_start`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='会费方案';

CREATE TABLE `fee_record` (
    `id`           BIGINT        NOT NULL AUTO_INCREMENT,
    `user_id`      BIGINT        NOT NULL COMMENT '应缴人',
    `category`     VARCHAR(8)    NOT NULL COMMENT 'DUES 会费 / GAME 球局分摊',
    `plan_id`      BIGINT        DEFAULT NULL COMMENT '会费方案 ID（DUES 时非空）',
    `game_id`      BIGINT        DEFAULT NULL COMMENT '球局 ID（GAME 时非空）',
    `title`        VARCHAR(64)   NOT NULL COMMENT '建单时的标题快照（方案名 / 球局标题 + 日期）',
    `amount`       DECIMAL(10,2) NOT NULL COMMENT '应缴金额（元）',
    `status`       TINYINT       NOT NULL DEFAULT 0 COMMENT '0 未缴 1 已缴',
    `paid_method`  VARCHAR(16)   DEFAULT NULL COMMENT '收款方式：转账 / 现金 / 其他',
    `paid_time`    DATETIME      DEFAULT NULL COMMENT '确认收款时间',
    `operator_id`  BIGINT        DEFAULT NULL COMMENT '确认收款的操作人',
    `remark`       VARCHAR(100)  DEFAULT NULL COMMENT '备注',
    `deleted`      TINYINT       NOT NULL DEFAULT 0 COMMENT '0 正常 1 作废',
    `create_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `update_time`  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    -- 同一人同一方案只生成一张会费单；同一人同一球局只生成一张分摊单
    UNIQUE KEY `uk_fee_user_plan` (`user_id`, `plan_id`),
    UNIQUE KEY `uk_fee_user_game` (`user_id`, `game_id`),
    KEY `idx_fee_status` (`status`, `category`),
    KEY `idx_fee_user` (`user_id`, `status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='会费与活动分摊账单';
