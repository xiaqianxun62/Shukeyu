package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.dto.CultureTimelineRequest;
import com.yuyue.entity.CultureTimeline;
import com.yuyue.service.CultureTimelineService;
import com.yuyue.service.PermissionService;
import com.yuyue.web.UserContext;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.List;

/** 俱乐部文化时间线：GET 公开（官网首页），增改删需 settings:manage */
@RestController
@RequestMapping("culture-timeline")
@RequiredArgsConstructor
@Tag(name = "俱乐部文化时间线", description = "官网首页时间轴展示条目，管理端自定义编辑")
public class CultureTimelineController {

    private final CultureTimelineService service;
    private final PermissionService permissionService;

    @Operation(summary = "时间线列表", description = "公开接口，按事件日期升序")
    @GetMapping
    public ApiResponse<List<CultureTimeline>> list() {
        return ApiResponse.ok(service.list());
    }

    @Operation(summary = "时间线详情")
    @GetMapping("{id}")
    public ApiResponse<CultureTimeline> detail(@PathVariable Long id) {
        return ApiResponse.ok(service.detail(id));
    }

    @Operation(summary = "新增时间线条目", description = "仅管理员")
    @PostMapping
    @OperationLog("新增文化时间线条目")
    public ApiResponse<CultureTimeline> create(@Valid @RequestBody CultureTimelineRequest req) {
        requireAdmin();
        return ApiResponse.ok(service.create(req, UserContext.require()));
    }

    @Operation(summary = "编辑时间线条目", description = "仅管理员")
    @PutMapping("{id}")
    @OperationLog("编辑文化时间线条目")
    public ApiResponse<CultureTimeline> update(@PathVariable Long id,
                                               @Valid @RequestBody CultureTimelineRequest req) {
        requireAdmin();
        return ApiResponse.ok(service.update(id, req, UserContext.require()));
    }

    @Operation(summary = "删除时间线条目", description = "仅管理员，逻辑删除")
    @DeleteMapping("{id}")
    @OperationLog("删除文化时间线条目")
    public ApiResponse<Void> delete(@PathVariable Long id) {
        requireAdmin();
        service.delete(id);
        return ApiResponse.ok(null);
    }

    private void requireAdmin() {
        permissionService.requirePermission(UserContext.require(), PermissionService.P_SETTINGS_MANAGE);
    }
}
