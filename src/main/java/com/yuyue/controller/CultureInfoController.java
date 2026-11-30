package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.service.CultureInfoService;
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

import java.util.Map;

/** 俱乐部文化基础配置：GET 公开（官网读取），PUT 仅管理员（settings:manage），数据落库 */
@RestController
@RequestMapping("culture-info")
@RequiredArgsConstructor
@Tag(name = "俱乐部文化配置", description = "官网首页文化区块的标题/口号/介绍/价值观/照片，数据库存储")
public class CultureInfoController {

    private final CultureInfoService service;
    private final PermissionService permissionService;

    @Operation(summary = "文化配置", description = "公开接口；未配置时返回默认值并初始化数据库行")
    @GetMapping
    public ApiResponse<Map<String, String>> get() {
        return ApiResponse.ok(service.get());
    }

    @Operation(summary = "修改文化配置", description = "仅管理员；enabled/photos 显式传值，其余字段空串跳过")
    @PutMapping
    @OperationLog("修改俱乐部文化配置")
    public ApiResponse<Map<String, String>> update(@RequestBody(required = false) Map<String, String> patch) {
        permissionService.requirePermission(UserContext.require(), PermissionService.P_SETTINGS_MANAGE);
        return ApiResponse.ok(service.update(patch));
    }
}
