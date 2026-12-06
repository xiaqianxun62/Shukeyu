namespace ShukeyuNet.Api.Dtos;

public sealed record PlayerBriefDto(string Name, string? Avatar);

public sealed record MyMatchItemDto(
    long MatchId,
    long GameId,
    string GameTitle,
    DateOnly? GamePlayDate,
    int Format,
    int MyScore,
    int OppScore,
    int? MyWin,
    bool Settled,
    List<PlayerBriefDto> Teammates,
    List<PlayerBriefDto> Opponents,
    int? MyDelta,
    int? MyRatingAfter,
    DateTime? SettleTime);

public sealed record RatingHistoryItemDto(
    long Id,
    long UserId,
    long MatchId,
    int Category,
    int RatingBefore,
    int RatingAfter,
    int Delta,
    int KFactor,
    decimal Expected,
    int MarginDelta,
    decimal GenderAdjust,
    DateTime CreateTime,
    bool Deleted);

public sealed record GearCategoryCountDto(string Category, long Count);

public sealed record GearItemPageDto(
    List<GearItemDto> Items,
    List<GearCategoryCountDto> Categories,
    long Total,
    int Page,
    int PageSize,
    int Pages,
    bool HasMore);
