package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.dto.DashboardConfigResponse;
import com.yuyue.service.DashboardConfigService;
import com.yuyue.service.PermissionService;
import com.yuyue.web.UserContext;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/** 数据看板显示配置：GET 公开（首页读取显隐），PUT 仅管理员 */
@RestController
@RequestMapping("dashboard-config")
@RequiredArgsConstructor
@Tag(name = "数据看板配置", description = "看板指标显隐与 ELO 自定义分段设置")
public class DashboardConfigController {

    private final DashboardConfigService service;
    private final PermissionService permissionService;

    @Operation(summary = "看板配置", description = "公开接口")
    @GetMapping
    public ApiResponse<DashboardConfigResponse> get() {
        return ApiResponse.ok(service.get());
    }

    @Operation(summary = "修改看板配置", description = "仅管理员；分段整体覆盖")
    @PutMapping
    @OperationLog("修改数据看板配置")
    public ApiResponse<DashboardConfigResponse> update(@RequestBody DashboardConfigResponse.Patch patch) {
        permissionService.requirePermission(UserContext.require(), PermissionService.P_SETTINGS_MANAGE);
        return ApiResponse.ok(service.update(patch));
    }
}
