package com.yuyue.service;

import com.yuyue.entity.CultureInfo;
import com.yuyue.mapper.CultureInfoMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;

import java.util.LinkedHashMap;
import java.util.Map;

/** 俱乐部文化基础配置：数据库单行存储，首次读取时兼容迁移旧 Redis 配置 */
@Slf4j
@Service
@RequiredArgsConstructor
public class CultureInfoService {

    private final CultureInfoMapper mapper;
    private final SettingsService settingsService;

    /**
     * 默认配置（与旧 Redis 版 DEFAULT_CLUB_CULTURE 对齐）
     */
    private static final Map<String, String> DEFAULTS = Map.of(
            "enabled", "0",
            "title", "数科羽俱乐部",
            "slogan", "",
            "intro", "",
            "values", "",
            "photos", ""
    );

    /** 读取配置：数据库无记录时，用旧 Redis 配置（或默认值）初始化一行 */
    public Map<String, String> get() {
        CultureInfo row = mapper.selectById(CultureInfo.SINGLETON_ID);
        if (row == null) {
            row = initFromLegacy();
        }
        Map<String, String> out = new LinkedHashMap<>();
        out.put("enabled", row.getEnabled() != null && row.getEnabled() == 1 ? "1" : "0");
        out.put("title", nvl(row.getTitle()));
        out.put("slogan", nvl(row.getSlogan()));
        out.put("intro", nvl(row.getIntro()));
        out.put("values", nvl(row.getCoreValues()));
        out.put("photos", nvl(row.getPhotos()));
        return out;
    }

    /** 更新配置：enabled 显式传值（含 "0"），photos 支持显式清空，其余字段空串跳过 */
    public Map<String, String> update(Map<String, String> patch) {
        CultureInfo row = mapper.selectById(CultureInfo.SINGLETON_ID);
        if (row == null) {
            row = initFromLegacy();
        }
        if (patch != null) {
            if (patch.containsKey("enabled")) {
                row.setEnabled("1".equals(patch.get("enabled")) ? 1 : 0);
            }
            if (patch.containsKey("photos")) {
                row.setPhotos(patch.get("photos") == null ? "" : patch.get("photos").trim());
            }
            for (String key : DEFAULTS.keySet()) {
                if ("enabled".equals(key) || "photos".equals(key)) continue;
                String v = patch.get(key);
                if (v != null && !v.isBlank()) {
                    String trimmed = v.trim();
                    switch (key) {
                        case "title" -> row.setTitle(trimmed);
                        case "slogan" -> row.setSlogan(trimmed);
                        case "intro" -> row.setIntro(trimmed);
                        case "values" -> row.setCoreValues(trimmed);
                        default -> { }
                    }
                }
            }
        }
        mapper.updateById(row);
        log.info("俱乐部文化配置更新: enabled={}, title={}", row.getEnabled(), row.getTitle());
        return get();
    }

    /** 首次读取：把旧 Redis 配置（若有）迁到数据库，避免历史填写内容丢失 */
    private CultureInfo initFromLegacy() {
        Map<String, String> legacy;
        try {
            legacy = settingsService.getClubCulture();
        } catch (Exception e) {
            legacy = DEFAULTS;
        }
        CultureInfo row = new CultureInfo();
        row.setId(CultureInfo.SINGLETON_ID);
        row.setEnabled("1".equals(legacy.getOrDefault("enabled", "0")) ? 1 : 0);
        row.setTitle(orDefault(legacy, "title"));
        row.setSlogan(orDefault(legacy, "slogan"));
        row.setIntro(orDefault(legacy, "intro"));
        row.setCoreValues(orDefault(legacy, "values"));
        row.setPhotos(orDefault(legacy, "photos"));
        mapper.insert(row);
        log.info("俱乐部文化配置从 Redis 迁移到数据库完成");
        return row;
    }

    private static String orDefault(Map<String, String> m, String key) {
        String v = m.get(key);
        return v == null || v.isBlank() ? DEFAULTS.get(key) : v.trim();
    }

    private static String nvl(String s) {
        return s == null ? "" : s;
    }
}
