package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.dto.GearImportItem;
import com.yuyue.dto.GearImportResult;
import com.yuyue.dto.GearItemPage;
import com.yuyue.dto.GearItemRequest;
import com.yuyue.entity.GearItem;
import com.yuyue.service.GearItemService;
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
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import java.util.List;

/** 球友装备展示：GET 公开（官网），管理端 CRUD 需 settings:manage */
@RestController
@RequestMapping("gear-items")
@RequiredArgsConstructor
@Tag(name = "球友装备展示", description = "球拍/球鞋/球线/手胶/球包等装备展示，管理端自定义编辑")
public class GearItemController {

    private final GearItemService service;
    private final PermissionService permissionService;

    @Operation(summary = "装备列表", description = "公开接口，仅展示中的条目；支持 keyword/category 筛选，供我的装备墙图片选择器搜索")
    @GetMapping
    public ApiResponse<List<GearItem>> list(
            @RequestParam(required = false) String keyword,
            @RequestParam(required = false) String category) {
        return ApiResponse.ok(service.publicList(keyword, category));
    }

    @Operation(summary = "装备列表（分页）",
            description = "公开接口，仅供展示中的条目。默认每页 12 条（装备墙 4 列 × 3 行），"
                    + "返回 items + total + pages + hasMore；页码越界返回空数组。")
    @GetMapping("page")
    public ApiResponse<GearItemPage> page(
            @RequestParam(defaultValue = "1") int page,
            @RequestParam(defaultValue = "12") int pageSize,
            @RequestParam(required = false) String keyword,
            @RequestParam(required = false) String category) {
        return ApiResponse.ok(service.publicPage(keyword, category, page, pageSize));
    }

    @Operation(summary = "管理端装备列表", description = "含隐藏条目，需 settings:manage 权限")
    @GetMapping("manage")
    @OperationLog("查看装备管理列表")
    public ApiResponse<List<GearItem>> manageList() {
        requireAdmin();
        return ApiResponse.ok(service.adminList());
    }

    @Operation(summary = "装备详情")
    @GetMapping("{id}")
    public ApiResponse<GearItem> detail(@PathVariable Long id) {
        return ApiResponse.ok(service.detail(id));
    }

    @Operation(summary = "新增装备条目", description = "仅管理员")
    @PostMapping
    @OperationLog("新增装备展示条目")
    public ApiResponse<GearItem> create(@Valid @RequestBody GearItemRequest req) {
        requireAdmin();
        return ApiResponse.ok(service.create(req, UserContext.require()));
    }

    @Operation(summary = "编辑装备条目", description = "仅管理员")
    @PutMapping("{id}")
    @OperationLog("编辑装备展示条目")
    public ApiResponse<GearItem> update(@PathVariable Long id, @Valid @RequestBody GearItemRequest req) {
        requireAdmin();
        return ApiResponse.ok(service.update(id, req, UserContext.require()));
    }

    @Operation(summary = "删除装备条目", description = "仅管理员，逻辑删除")
    @DeleteMapping("{id}")
    @OperationLog("删除装备展示条目")
    public ApiResponse<Void> delete(@PathVariable Long id) {
        requireAdmin();
        service.delete(id);
        return ApiResponse.ok(null);
    }

    @Operation(summary = "批量导入装备条目",
            description = "仅管理员。请求体直接是条目数组，字段可用中文键（分类/装备名称/商品代码/简介…）"
                    + "或英文键；商品代码相同视为同一款，重复导入只会更新不会重复新增。"
                    + "overwrite=false 时只新增缺失条目，已存在的原样保留。")
    @PostMapping("import")
    @OperationLog("批量导入装备条目")
    public ApiResponse<GearImportResult> importItems(
            @RequestBody List<GearImportItem> items,
            @RequestParam(defaultValue = "true") boolean overwrite) {
        requireAdmin();
        return ApiResponse.ok(service.importItems(items, overwrite, UserContext.require()));
    }

    private void requireAdmin() {
        permissionService.requirePermission(UserContext.require(), PermissionService.P_SETTINGS_MANAGE);
    }
}
