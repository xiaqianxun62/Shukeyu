package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDate;
import java.time.LocalDateTime;

/**
 * MCP 采集到的外部赛事线索。
 * 只保存检索结果，不参与报名/编排/ELO。
 */
@Data
@TableName("mcp_match")
public class McpMatch {

    @TableId(type = IdType.AUTO)
    private Long id;

    private String name;
    private LocalDate startDate;
    private String place;
    private LocalDate deadline;
    private String fee;
    private String organizer;
    private String link;
    private String source;

    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;
    private LocalDateTime updateTime;
}
