package com.yuyue.dto;

import lombok.Builder;
import lombok.Data;

import java.time.LocalDateTime;

/** 首页球友装备墙公开展示条目 */
@Data
@Builder
public class PublicUserGearDto {
    private Long id;
    private Long userId;
    private String ownerName;
    private String ownerAvatar;
    private String category;
    private String name;
    private String brand;
    private String model;
    private String description;
    private String price;
    private String link;
    private String photos;
    private String source;
    private LocalDateTime createTime;
}
