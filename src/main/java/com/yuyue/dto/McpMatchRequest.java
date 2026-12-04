package com.yuyue.dto;

import com.fasterxml.jackson.annotation.JsonProperty;
import lombok.Data;

/** badminton-scout 的 save_match 推送过来的字段（snake_case）。 */
@Data
public class McpMatchRequest {

    @JsonProperty("name")
    private String name;

    @JsonProperty("start_date")
    private String startDate;

    @JsonProperty("place")
    private String place;

    @JsonProperty("deadline")
    private String deadline;

    @JsonProperty("fee")
    private String fee;

    @JsonProperty("organizer")
    private String organizer;

    @JsonProperty("link")
    private String link;

    @JsonProperty("source")
    private String source;
}
