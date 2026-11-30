package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.entity.UserGearPhoto;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.UserGearPhotoMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;

import java.util.List;

/** 我的装备墙实拍图库：只操作当前登录用户的图片 */
@Slf4j
@Service
@RequiredArgsConstructor
public class UserGearPhotoService {

    private final UserGearPhotoMapper mapper;

    public List<UserGearPhoto> listMine(Long userId) {
        return mapper.selectList(new LambdaQueryWrapper<UserGearPhoto>()
                .eq(UserGearPhoto::getUserId, userId)
                .orderByDesc(UserGearPhoto::getId));
    }

    public UserGearPhoto create(Long userId, String url) {
        UserGearPhoto row = new UserGearPhoto();
        row.setUserId(userId);
        row.setUrl(url);
        mapper.insert(row);
        log.info("我的实拍图新增: userId={}, id={}", userId, row.getId());
        return row;
    }

    public void delete(Long userId, Long id) {
        UserGearPhoto row = mapper.selectById(id);
        if (row == null || !userId.equals(row.getUserId())) {
            throw new BizException(ErrorCode.NOT_FOUND, "图片不存在");
        }
        mapper.deleteById(id);
    }
}
