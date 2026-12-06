package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.dto.McpMatchPage;
import com.yuyue.dto.McpMatchRequest;
import com.yuyue.service.McpService;
import com.yuyue.service.PermissionService;
import com.yuyue.web.UserContext;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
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

import java.util.Map;

/**
 * 接收 badminton-scout MCP 采集到的赛事线索，并把线索池开放给管理页。
 * 入库需要登录：MCP 侧用 SHUKEYU_API_TOKEN 传 JWT；查看/删除需 tournament:manage。
 */
@Tag(name = "MCP 赛事采集", description = "外部赛事通知的入库通道与线索池")
@RestController
@RequestMapping("/mcp")
@RequiredArgsConstructor
public class McpController {

    private final McpService mcpService;
    private final PermissionService permissionService;

    @Operation(summary = "赛事线索入库", description = "按 (name, start_date) 幂等写入")
    @PostMapping("matches")
    @OperationLog("MCP赛事入库")
    public ApiResponse<Map<String, Object>> save(@RequestBody McpMatchRequest request) {
        UserContext.require();
        return ApiResponse.ok(mcpService.save(request));
    }

    @Operation(summary = "赛事线索分页",
            description = "需 tournament:manage。按入库时间倒序；keyword 匹配名称/地点/主办方，"
                    + "source 精确匹配来源，status=upcoming|past|undated 按比赛日期过滤（默认 all），"
                    + "published=online|pending 按上架状态过滤（默认 all）")
    @GetMapping("matches")
    public ApiResponse<McpMatchPage> page(
            @RequestParam(defaultValue = "1") int page,
            @RequestParam(defaultValue = "20") int pageSize,
            @RequestParam(required = false) String keyword,
            @RequestParam(required = false) String source,
            @RequestParam(defaultValue = "all") String status,
            @RequestParam(defaultValue = "all") String published) {
        requireManage();
        return ApiResponse.ok(mcpService.page(keyword, source, status, published, page, pageSize));
    }

    @Operation(summary = "赛事广场（公开）",
            description = "无需登录。只返回已上架且未结束的赛事，按比赛日期从近到远，日期待定的排最后")
    @GetMapping("matches/public")
    public ApiResponse<McpMatchPage> publicPage(
            @RequestParam(defaultValue = "1") int page,
            @RequestParam(defaultValue = "12") int pageSize,
            @RequestParam(required = false) String keyword) {
        return ApiResponse.ok(mcpService.publicPage(keyword, page, pageSize));
    }

    @Operation(summary = "赛事线索上架 / 下架",
            description = "需 tournament:manage。MCP 直推的线索默认待审核，上架后才进赛事广场")
    @PutMapping("matches/{id}/published")
    @OperationLog("MCP赛事线索上架")
    public ApiResponse<Void> setPublished(@PathVariable Long id,
                                          @RequestParam(defaultValue = "true") boolean published) {
        requireManage();
        mcpService.setPublished(id, published);
        return ApiResponse.ok(null);
    }

    @Operation(summary = "删除赛事线索", description = "需 tournament:manage，逻辑删除")
    @DeleteMapping("matches/{id}")
    @OperationLog("删除MCP赛事线索")
    public ApiResponse<Void> delete(@PathVariable Long id) {
        requireManage();
        mcpService.delete(id);
        return ApiResponse.ok(null);
    }

    /** 线索池与赛事同域，沿用 tournament:manage（管理员天然持有） */
    private void requireManage() {
        permissionService.requirePermission(UserContext.require(), PermissionService.P_TOURNAMENT_MANAGE);
    }
}
