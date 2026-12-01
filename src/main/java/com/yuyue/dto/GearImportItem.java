package com.yuyue.dto;

import com.fasterxml.jackson.annotation.JsonAlias;
import lombok.Data;

/**
 * 批量导入装备库的一条数据。
 *
 * <p>字段名同时接受官方数据文件里的中文键（{@code 装备名称 / 商品代码 / 简介 …}）和英文键，
 * 所以运维直接把抓下来的 JSON 数组 POST 到 {@code /gear-items/import} 即可，
 * 不需要先手工改键名。
 */
@Data
public class GearImportItem {

    /** 分类：球拍 / 球鞋 / 球线 / 配件 / 球包 / 球服 / 羽毛球 … */
    @JsonAlias("分类")
    private String category;

    /** 装备名称 */
    @JsonAlias("装备名称")
    private String name;

    /** 品牌 */
    @JsonAlias("品牌")
    private String brand;

    /** 型号 */
    @JsonAlias("型号")
    private String model;

    /** 商品代码 / 官方货号：同一款商品多张图靠它合并成一条 */
    @JsonAlias("商品代码")
    private String skuCode;

    /** 系列，如「天斧系列」 */
    @JsonAlias("系列")
    private String series;

    /** 产地，如「日本制造」 */
    @JsonAlias("产地")
    private String originPlace;

    /** 简介 / 规格参数（自由文本） */
    @JsonAlias("简介")
    private String description;

    /** 参考价格（自由文本，如 ¥2080） */
    @JsonAlias("参考价格")
    private String price;

    /** 参考链接 */
    @JsonAlias("参考链接")
    private String link;

    /** 图片 URL；同一款商品的多张图会被合并进 photos（换行分隔） */
    @JsonAlias({"图片URL", "photos"})
    private String photoUrl;

    /** 展示顺序，不传按 0 */
    @JsonAlias("排序")
    private Integer sort;
}
