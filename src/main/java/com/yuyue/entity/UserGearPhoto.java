package com.yuyue.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableLogic;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.time.LocalDateTime;

/** 我的装备墙：用户自己的实拍图库条目 */
@Data
@TableName("user_gear_photo")
public class UserGearPhoto {

    @TableId(type = IdType.AUTO)
    private Long id;

    private Long userId;
    private String url;

    @TableLogic
    private Integer deleted;

    private LocalDateTime createTime;
}
