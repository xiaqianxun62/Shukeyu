using System.Text.Json.Serialization;

namespace ShukeyuNet.Api.Dtos;

/// <summary>badminton-scout 的 save_match 推送字段（snake_case）。</summary>
public sealed record McpMatchRequest(
    [property: JsonPropertyName("name")] string? Name = null,
    [property: JsonPropertyName("start_date")] string? StartDate = null,
    [property: JsonPropertyName("place")] string? Place = null,
    [property: JsonPropertyName("deadline")] string? Deadline = null,
    [property: JsonPropertyName("fee")] string? Fee = null,
    [property: JsonPropertyName("organizer")] string? Organizer = null,
    [property: JsonPropertyName("link")] string? Link = null,
    [property: JsonPropertyName("source")] string? Source = null);

public sealed record McpMatchResultDto(string Status, long Id, string Name);
