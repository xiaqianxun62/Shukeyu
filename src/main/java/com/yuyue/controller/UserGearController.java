package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.ErrorCode;
import com.yuyue.common.OperationLog;
import com.yuyue.config.UploadProperties;
import com.yuyue.dto.UserGearReorderRequest;
import com.yuyue.dto.UserGearRequest;
import com.yuyue.entity.UserGearItem;
import com.yuyue.exception.BizException;
import com.yuyue.service.UserGearItemService;
import com.yuyue.util.ImageUtils;
import com.yuyue.web.UserContext;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.multipart.MultipartFile;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.util.List;
import java.util.Locale;
import java.util.Random;
import java.util.Set;

/** 我的装备墙：全部接口需登录，数据严格按 UserContext 隔离 */
@Slf4j
@RestController
@RequestMapping("user-gear")
@RequiredArgsConstructor
@Tag(name = "我的装备墙", description = "登录用户按分类维护自己的装备网格，支持装备库选择与自定义上传")
public class UserGearController {

    private static final Set<String> PHOTO_EXT_WHITELIST = Set.of("jpg", "jpeg", "png", "webp", "gif");
    private static final Random RANDOM = new Random();

    private final UserGearItemService service;
    private final UploadProperties uploadProperties;

    @Operation(summary = "我的装备列表")
    @GetMapping
    public ApiResponse<List<UserGearItem>> list() {
        return ApiResponse.ok(service.listMine(UserContext.require()));
    }

    @Operation(summary = "添加我的装备")
    @PostMapping
    @OperationLog("添加我的装备")
    public ApiResponse<UserGearItem> create(@Valid @RequestBody UserGearRequest req) {
        return ApiResponse.ok(service.create(UserContext.require(), req));
    }

    @Operation(summary = "编辑我的装备")
    @PutMapping("{id}")
    @OperationLog("编辑我的装备")
    public ApiResponse<UserGearItem> update(@PathVariable Long id, @Valid @RequestBody UserGearRequest req) {
        return ApiResponse.ok(service.update(UserContext.require(), id, req));
    }

    @Operation(summary = "删除我的装备")
    @DeleteMapping("{id}")
    @OperationLog("删除我的装备")
    public ApiResponse<Void> delete(@PathVariable Long id) {
        service.delete(UserContext.require(), id);
        return ApiResponse.ok(null);
    }

    @Operation(summary = "我的装备排序", description = "传同一分类内完整有序 ID 列表")
    @PutMapping("reorder")
    @OperationLog("调整我的装备排序")
    public ApiResponse<Void> reorder(@Valid @RequestBody UserGearReorderRequest req) {
        service.reorder(UserContext.require(), req);
        return ApiResponse.ok(null);
    }

    /**
     * 上传我的装备图片：通用图片上传，落盘并返回可公开访问的 /uploads/xxx URL；
     * 同时生成缩略图供前端 SmartImage 优先加载。
     */
    @Operation(summary = "上传我的装备图片", description = "multipart/form-data，文件字段名 file；返回 /uploads/xxx URL")
    @PostMapping("upload-photo")
    @OperationLog("上传我的装备图片")
    public ApiResponse<String> uploadPhoto(@RequestParam("file") MultipartFile file) {
        if (file == null || file.isEmpty()) {
            return ApiResponse.fail(ErrorCode.PARAM_ERROR, "图片文件不能为空");
        }
        String contentType = file.getContentType();
        if (contentType == null || !contentType.startsWith("image/")) {
            return ApiResponse.fail(ErrorCode.PARAM_ERROR, "仅支持图片格式");
        }
        if (file.getSize() > uploadProperties.getMaxSize()) {
            return ApiResponse.fail(ErrorCode.PARAM_ERROR, "文件大小超过限制");
        }
        String ext = pickExt(file.getOriginalFilename());
        String fileName = "gear_" + System.currentTimeMillis() + "_" + RANDOM.nextInt(10000) + "." + ext;
        Path dir = Paths.get(uploadProperties.getDir()).toAbsolutePath().normalize();
        try {
            Files.createDirectories(dir);
            Path target = dir.resolve(fileName).normalize();
            if (!target.startsWith(dir)) {
                return ApiResponse.fail(ErrorCode.PARAM_ERROR, "非法文件名");
            }
            file.transferTo(target.toFile());
            try {
                ImageUtils.generateThumbnail(target, dir.resolve(ImageUtils.thumbFileName(fileName)),
                        ImageUtils.COVER_THUMB_SIZE, ImageUtils.COVER_THUMB_SIZE,
                        contentType, file.getOriginalFilename());
            } catch (Exception e) {
                log.warn("装备图片缩略图生成失败（不影响主流程）: {}", fileName, e);
            }
        } catch (IOException e) {
            return ApiResponse.fail(ErrorCode.SYSTEM_ERROR, "装备图片保存失败");
        }
        return ApiResponse.ok(uploadProperties.getUrlPrefix() + "/" + fileName);
    }

    private String pickExt(String originalFilename) {
        if (originalFilename == null || originalFilename.isBlank()) {
            throw new BizException(ErrorCode.PARAM_ERROR, "文件名不能为空");
        }
        int dot = originalFilename.lastIndexOf('.');
        if (dot < 0 || dot == originalFilename.length() - 1) {
            throw new BizException(ErrorCode.PARAM_ERROR, "文件缺少扩展名");
        }
        String ext = originalFilename.substring(dot + 1).toLowerCase(Locale.ROOT);
        if (!PHOTO_EXT_WHITELIST.contains(ext)) {
            throw new BizException(ErrorCode.PARAM_ERROR, "仅支持 jpg/jpeg/png/webp/gif 格式");
        }
        return ext;
    }
}
