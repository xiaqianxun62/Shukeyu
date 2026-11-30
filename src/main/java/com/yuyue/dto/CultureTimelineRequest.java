package com.yuyue.dto;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.time.LocalDate;

/** 新增/编辑文化时间线条目 */
@Data
public class CultureTimelineRequest {

    @NotNull(message = "事件日期不能为空")
    private LocalDate eventDate;

    @NotBlank(message = "事件标题不能为空")
    @Size(max = 100, message = "事件标题不能超过 100 字")
    private String title;

    @Size(max = 2000, message = "事件描述不能超过 2000 字")
    private String description;

    @Size(max = 32, message = "标签不能超过 32 字")
    private String tag;

    /** 图片 URL，换行分隔（/uploads/xxx），空串表示清空 */
    private String photos;
}
