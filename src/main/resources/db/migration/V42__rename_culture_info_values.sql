-- values 是 MariaDB 保留字，MyBatis-Plus 生成的 SQL 未加反引号会语法报错
ALTER TABLE `culture_info` CHANGE COLUMN `values` `core_values` TEXT NULL COMMENT '核心价值观（每行一条）';
