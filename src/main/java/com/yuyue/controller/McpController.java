package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.dto.McpMatchRequest;
import com.yuyue.service.McpService;
import com.yuyue.web.UserContext;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.Map;

/**
 * 接收 badminton-scout MCP 采集到的赛事线索。
 * 需要登录：MCP 侧用 SHUKEYU_API_TOKEN 传 JWT。
 */
@Tag(name = "MCP 赛事采集", description = "外部赛事通知的入库通道")
@RestController
@RequestMapping("/mcp")
@RequiredArgsConstructor
public class McpController {

    private final McpService mcpService;

    @Operation(summary = "赛事线索入库", description = "按 (name, start_date) 幂等写入")
    @PostMapping("matches")
    @OperationLog("MCP赛事入库")
    public ApiResponse<Map<String, Object>> save(@RequestBody McpMatchRequest request) {
        UserContext.require();
        return ApiResponse.ok(mcpService.save(request));
    }
}
