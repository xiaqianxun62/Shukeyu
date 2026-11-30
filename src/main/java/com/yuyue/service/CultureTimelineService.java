package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.common.ErrorCode;
import com.yuyue.dto.CultureTimelineRequest;
import com.yuyue.entity.CultureTimeline;
import com.yuyue.exception.BizException;
import com.yuyue.mapper.CultureTimelineMapper;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;

import java.time.LocalDate;
import java.util.List;

/** 俱乐部文化时间线：数据落库，管理端 CRUD，官网公开只读 */
@Slf4j
@Service
@RequiredArgsConstructor
public class CultureTimelineService {

    private final CultureTimelineMapper mapper;

    /** 全部条目（按日期升序，旧 → 新） */
    public List<CultureTimeline> list() {
        return mapper.selectList(new LambdaQueryWrapper<CultureTimeline>()
                .orderByAsc(CultureTimeline::getEventDate)
                .orderByAsc(CultureTimeline::getId));
    }

    public CultureTimeline detail(Long id) {
        CultureTimeline row = mapper.selectById(id);
        if (row == null) {
            throw new BizException(ErrorCode.NOT_FOUND, "时间线条目不存在");
        }
        return row;
    }

    public CultureTimeline create(CultureTimelineRequest req, Long operatorId) {
        CultureTimeline row = new CultureTimeline();
        apply(row, req);
        row.setCreatedBy(operatorId);
        mapper.insert(row);
        log.info("文化时间线新增: id={}, title={}", row.getId(), row.getTitle());
        return row;
    }

    public CultureTimeline update(Long id, CultureTimelineRequest req, Long operatorId) {
        CultureTimeline row = detail(id);
        apply(row, req);
        row.setCreatedBy(operatorId);
        mapper.updateById(row);
        log.info("文化时间线更新: id={}, title={}", id, row.getTitle());
        return row;
    }

    /** 逻辑删除（@TableLogic） */
    public void delete(Long id) {
        detail(id);
        mapper.deleteById(id);
        log.info("文化时间线删除: id={}", id);
    }

    private void apply(CultureTimeline row, CultureTimelineRequest req) {
        row.setEventDate(req.getEventDate() == null ? LocalDate.now() : req.getEventDate());
        row.setTitle(req.getTitle().trim());
        row.setDescription(req.getDescription() == null ? null : req.getDescription().trim());
        row.setTag(req.getTag() == null || req.getTag().isBlank() ? null : req.getTag().trim());
        row.setPhotos(req.getPhotos() == null || req.getPhotos().isBlank() ? null : req.getPhotos().trim());
    }
}
