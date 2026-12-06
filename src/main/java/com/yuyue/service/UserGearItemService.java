package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.baomidou.mybatisplus.core.metadata.IPage;
import com.baomidou.mybatisplus.extension.plugins.pagination.Page;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.PublicUserGearDto;
import com.yuyue.dto.PublicUserGearPageDto;
import com.yuyue.dto.UserGearReorderRequest;
import com.yuyue.dto.UserGearRequest;
import com.yuyue.entity.User;
import com.yuyue.entity.UserGearItem;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.UserGearItemMapper;
import com.yuyue.mapper.UserMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;

import java.util.Collections;
import java.util.List;
import java.util.Map;
import java.util.function.Function;
import java.util.stream.Collectors;

/** 我的装备墙：登录用户按分类维护自己的装备网格，数据落库 */
@Slf4j
@Service
@RequiredArgsConstructor
public class UserGearItemService {

    private final UserGearItemMapper mapper;
    private final UserMapper userMapper;

    /** 首页球友装备墙：公开分页，只展示带图片的装备 */
    public PublicUserGearPageDto listPublic(int page, int pageSize) {
        int current = Math.max(1, page);
        int size = Math.min(24, Math.max(1, pageSize));
        LambdaQueryWrapper<UserGearItem> query = new LambdaQueryWrapper<UserGearItem>()
                .isNotNull(UserGearItem::getPhotos)
                .ne(UserGearItem::getPhotos, "")
                .orderByAsc(UserGearItem::getSort)
                .orderByDesc(UserGearItem::getCreateTime)
                .orderByDesc(UserGearItem::getId);
        IPage<UserGearItem> result = mapper.selectPage(new Page<>(current, size), query);

        List<UserGearItem> rows = result.getRecords();
        List<Long> userIds = rows.stream().map(UserGearItem::getUserId).distinct().toList();
        Map<Long, User> users = userIds.isEmpty()
                ? Collections.emptyMap()
                : userMapper.selectBatchIds(userIds).stream()
                    .collect(Collectors.toMap(User::getId, Function.identity(), (a, b) -> a));

        List<PublicUserGearDto> items = rows.stream().map(row -> {
            User user = users.get(row.getUserId());
            return PublicUserGearDto.builder()
                    .id(row.getId())
                    .userId(row.getUserId())
                    .ownerName(displayName(user))
                    .ownerAvatar(user == null ? null : user.getAvatar())
                    .category(row.getCategory())
                    .name(row.getName())
                    .brand(row.getBrand())
                    .model(row.getModel())
                    .description(row.getDescription())
                    .price(row.getPrice())
                    .link(row.getLink())
                    .photos(row.getPhotos())
                    .source(row.getSource())
                    .createTime(row.getCreateTime())
                    .build();
        }).toList();

        return PublicUserGearPageDto.builder()
                .items(items)
                .page(current)
                .pageSize(size)
                .total((int) result.getTotal())
                .pages((int) result.getPages())
                .build();
    }

    private static String displayName(User user) {
        if (user == null) return "球友";
        Integer nameDisplay = user.getNameDisplay();
        if (nameDisplay != null && nameDisplay == 0 && notBlank(user.getName())) return user.getName().trim();
        if (notBlank(user.getNickname())) return user.getNickname().trim();
        if (notBlank(user.getName())) return user.getName().trim();
        return "球友" + user.getId();
    }

    private static boolean notBlank(String value) {
        return value != null && !value.isBlank();
    }

    /** 当前用户全部装备，按分类、排序升序（前端再按分类分组渲染网格） */
    public List<UserGearItem> listMine(Long userId) {
        return mapper.selectList(new LambdaQueryWrapper<UserGearItem>()
                .eq(UserGearItem::getUserId, userId)
                .orderByAsc(UserGearItem::getCategory)
                .orderByAsc(UserGearItem::getSort)
                .orderByAsc(UserGearItem::getId));
    }

    public UserGearItem create(Long userId, UserGearRequest req) {
        UserGearItem row = new UserGearItem();
        apply(row, req);
        row.setUserId(userId);
        mapper.insert(row);
        log.info("我的装备新增: userId={}, id={}, name={}", userId, row.getId(), row.getName());
        return row;
    }

    public UserGearItem update(Long userId, Long id, UserGearRequest req) {
        UserGearItem row = requireMine(userId, id);
        apply(row, req);
        mapper.updateById(row);
        log.info("我的装备更新: userId={}, id={}, name={}", userId, id, row.getName());
        return row;
    }

    public void delete(Long userId, Long id) {
        requireMine(userId, id);
        mapper.deleteById(id);
        log.info("我的装备删除: userId={}, id={}", userId, id);
    }

    /** 同一分类内重排：校验所有 ID 都属于当前用户，再按传入顺序写回 sort */
    public void reorder(Long userId, UserGearReorderRequest req) {
        List<Long> ids = req.getIds();
        List<UserGearItem> rows = mapper.selectBatchIds(ids);
        if (rows.size() != ids.size()) {
            throw new BizException(ErrorCode.NOT_FOUND, "装备条目不存在");
        }
        for (UserGearItem row : rows) {
            if (!userId.equals(row.getUserId())) {
                throw new BizException(ErrorCode.FORBIDDEN, "不能调整他人的装备");
            }
        }
        int sort = 0;
        for (Long id : ids) {
            UserGearItem patch = new UserGearItem();
            patch.setId(id);
            patch.setSort(sort++);
            mapper.updateById(patch);
        }
    }

    private UserGearItem requireMine(Long userId, Long id) {
        UserGearItem row = mapper.selectById(id);
        if (row == null || !userId.equals(row.getUserId())) {
            throw new BizException(ErrorCode.NOT_FOUND, "装备条目不存在");
        }
        return row;
    }

    private void apply(UserGearItem row, UserGearRequest req) {
        row.setCategory(req.getCategory().trim());
        row.setName(req.getName().trim());
        row.setBrand(blankToNull(req.getBrand()));
        row.setModel(blankToNull(req.getModel()));
        row.setDescription(blankToNull(req.getDescription()));
        row.setPrice(blankToNull(req.getPrice()));
        row.setLink(blankToNull(req.getLink()));
        row.setPhotos(req.getPhotos() == null || req.getPhotos().isBlank() ? null : req.getPhotos().trim());
        String source = req.getSource();
        row.setSource("library".equals(source) ? "library" : "custom");
        row.setSourceGearId("library".equals(source) ? req.getSourceGearId() : null);
        row.setSort(req.getSort() == null ? 0 : req.getSort());
    }

    private static String blankToNull(String s) {
        if (s == null) return null;
        String t = s.trim();
        return t.isEmpty() ? null : t;
    }
}
