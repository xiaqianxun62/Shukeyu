package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import java.time.Instant;
import java.util.Map;

/**
 * 服务健康检查：公开接口，对齐 C# GET /api/health。
 */
@Tag(name = "健康检查", description = "服务存活状态")
@RestController
@RequestMapping("health")
public class HealthController {

    @Operation(summary = "服务健康状态")
    @GetMapping
    public ApiResponse<Map<String, Object>> health() {
        return ApiResponse.ok(Map.of(
                "status", "ok",
                "service", "shukeyu-java",
                "timestamp", Instant.now().toString()));
    }
}
