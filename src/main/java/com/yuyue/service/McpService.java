package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.McpMatchRequest;
import com.yuyue.entity.McpMatch;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.McpMatchMapper;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Service;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.HashMap;
import java.util.Map;

/**
 * 接收 MCP 采集到的赛事线索：按 (name, start_date) 幂等写入，重复推送只刷新字段。
 */
@Service
@RequiredArgsConstructor
public class McpService {

    private final McpMatchMapper mapper;

    public Map<String, Object> save(McpMatchRequest req) {
        String name = req.getName() == null ? "" : req.getName().trim();
        if (name.length() < 4) {
            throw new BizException(ErrorCode.PARAM_ERROR, "赛事名称过短");
        }
        if (name.length() > 128) {
            name = name.substring(0, 128);
        }

        LocalDate startDate = parseDate(req.getStartDate());
        LambdaQueryWrapper<McpMatch> query = new LambdaQueryWrapper<McpMatch>().eq(McpMatch::getName, name);
        if (startDate == null) query.isNull(McpMatch::getStartDate);
        else query.eq(McpMatch::getStartDate, startDate);
        McpMatch existing = mapper.selectOne(query);

        boolean duplicate = existing != null;
        McpMatch row = existing == null ? new McpMatch() : existing;
        row.setName(name);
        row.setStartDate(startDate);
        row.setPlace(trimToNull(req.getPlace(), 128));
        row.setDeadline(parseDate(req.getDeadline()));
        row.setFee(trimToNull(req.getFee(), 64));
        row.setOrganizer(trimToNull(req.getOrganizer(), 128));
        row.setLink(trimToNull(req.getLink(), 512));
        row.setSource(trimToNull(req.getSource(), 16));
        row.setUpdateTime(LocalDateTime.now());

        if (duplicate) mapper.updateById(row);
        else mapper.insert(row);

        Map<String, Object> result = new HashMap<>();
        result.put("status", duplicate ? "duplicate" : "saved");
        result.put("id", row.getId());
        result.put("name", name);
        return result;
    }

    private static LocalDate parseDate(String value) {
        if (value == null || value.isBlank()) return null;
        try {
            return LocalDate.parse(value.trim());
        } catch (Exception ignored) {
            return null;
        }
    }

    private static String trimToNull(String value, int max) {
        if (value == null || value.isBlank()) return null;
        String trimmed = value.trim();
        return trimmed.length() <= max ? trimmed : trimmed.substring(0, max);
    }
}
