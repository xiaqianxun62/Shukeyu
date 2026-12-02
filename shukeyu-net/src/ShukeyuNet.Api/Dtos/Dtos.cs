namespace ShukeyuNet.Api.Dtos;

public sealed record RegisterRequest(
    string Account,
    string Name,
    string Password,
    int Gender = 1,
    string? Nickname = null,
    string? CaptchaUuid = null,
    string? CaptchaCode = null);

public sealed record LoginRequest(
    string Account,
    string Password,
    string? CaptchaUuid = null,
    string? CaptchaCode = null);

public sealed record ChangePasswordRequest(string? OldPassword, string NewPassword);

public sealed record AuthResult(
    string? Token,
    DateTime? ExpiresAt,
    long UserId,
    string Name,
    string? Nickname,
    int NameDisplay,
    int Gender,
    string? Account,
    bool HasPassword,
    string? Avatar,
    int Rating,
    int GamesPlayed,
    int RatingSingles,
    int SinglesWin,
    int SinglesLoss,
    int RatingDoubles,
    int DoublesWin,
    int DoublesLoss,
    int RatingMixed,
    int MixedWin,
    int MixedLoss,
    IReadOnlyList<string> Permissions,
    bool IsVerified,
    bool? NewUser = null);

public sealed record CaptchaResult(string Uuid, string Image);

public sealed record NameCheckResult(bool Available);

public sealed record WxLoginRequest(string Code, string? NickName = null, string? AvatarUrl = null);

public sealed record ProfileUpdateRequest(
    string? Name = null,
    string? Nickname = null,
    int? NameDisplay = null,
    int? Gender = null,
    string? Account = null,
    string? Avatar = null);

public sealed record AvatarResult(string Avatar);

public sealed record UserDto(
    long Id,
    string? Account,
    string Name,
    string? Nickname,
    int Gender,
    string? Avatar,
    int Rating,
    int GamesPlayed,
    bool IsVerified,
    int NameDisplay,
    int WinCount,
    int LossCount,
    DateTime CreateTime,
    DateTime UpdateTime);

public sealed record AssignRolesRequest(List<string>? Roles = null, List<long>? RoleIds = null);

public sealed record RoleViewDto(string Code, string Name);

public sealed record PermissionViewDto(string Code, string Name);

public sealed record RolePermissionViewDto(string Code, string Name, List<PermissionViewDto> Permissions);

public sealed record GearItemDto(
    long Id,
    string Category,
    string Name,
    string? Brand,
    string? Model,
    string? SkuCode,
    string? Series,
    string? OriginPlace,
    string? Description,
    string? Price,
    string? Link,
    string? Photos,
    int Sort,
    string TileSize,
    bool Enabled);

public sealed record GearPayload(
    string Category,
    string Name,
    string? Brand = null,
    string? Model = null,
    string? SkuCode = null,
    string? Series = null,
    string? OriginPlace = null,
    string? Description = null,
    string? Price = null,
    string? Link = null,
    string? Photos = null,
    int Sort = 0,
    string TileSize = "1x1",
    bool Enabled = true);

public sealed record GearImportItemDto(
    string? Category = null,
    string? Name = null,
    string? Brand = null,
    string? Model = null,
    string? SkuCode = null,
    string? Series = null,
    string? OriginPlace = null,
    string? Description = null,
    string? Price = null,
    string? Link = null,
    string? PhotoUrl = null);

public sealed record GearImportFailureDto(int Index, string? Name, string Reason);

public sealed record GearImportResultDto(
    int Total,
    int Created,
    int Updated,
    int Skipped,
    int Failed,
    List<GearImportFailureDto> Failures);

public sealed record UserGearDto(
    long Id,
    long UserId,
    string Category,
    string Name,
    string? Brand,
    string? Model,
    string? Description,
    string? Price,
    string? Link,
    string? Photos,
    string Source,
    long? SourceGearId,
    int Sort);

public sealed record UserGearPayload(
    string Category,
    string Name,
    string? Brand = null,
    string? Model = null,
    string? Description = null,
    string? Price = null,
    string? Link = null,
    string? Photos = null,
    string Source = "custom",
    long? SourceGearId = null,
    int Sort = 0);

public sealed record ReorderRequest(List<long> Ids);

public sealed record UserGearPhotoDto(long Id, long UserId, string Url, DateTime CreateTime);

public sealed record PublicUserGearDto(
    long Id,
    long UserId,
    string OwnerName,
    string? OwnerAvatar,
    string Category,
    string Name,
    string? Brand,
    string? Model,
    string? Description,
    string? Price,
    string? Link,
    string? Photos,
    string Source,
    DateTime CreateTime);

public sealed record PublicUserGearPageDto(
    List<PublicUserGearDto> Items,
    int Page,
    int PageSize,
    int Total,
    int Pages);

public sealed record RegistrationItemDto(
    long UserId,
    string DisplayName,
    string? Avatar,
    int Gender,
    int Rating);

public sealed record GameDto(
    long Id,
    string Title,
    int Mode,
    string? Location,
    long? CourtId,
    string? CourtName,
    decimal? CourtLat,
    decimal? CourtLng,
    string? Remark,
    DateOnly? PlayDate,
    TimeSpan? StartTime,
    TimeSpan? EndTime,
    int MaxPlayers,
    int CourtCount,
    int? SchemeId,
    int Status,
    long CreatorId,
    int Hidden,
    int IsVerified,
    string? CreatorName,
    string? CreatorAvatar,
    int? CreatorGender,
    int? CreatorRating,
    string? Cover,
    int RegisteredCount,
    List<RegistrationItemDto> Registrations);

public sealed record GameCreateRequest(
    string Title,
    int Mode = 0,
    string? Location = null,
    long? CourtId = null,
    DateOnly? PlayDate = null,
    TimeSpan? StartTime = null,
    TimeSpan? EndTime = null,
    int MaxPlayers = 12,
    string? Cover = null,
    int CourtCount = 2,
    string? Remark = null,
    bool IsVerified = false);

public sealed record ArrangeRequest(int? SchemeId = null, bool RoundRobin = false);

public sealed record ArrangeMatchDto(int Format, List<long> TeamA, List<long> TeamB);

public sealed record ArrangeResponseDto(
    long GameId,
    int SchemeId,
    string SchemeName,
    bool RoundRobin,
    List<ArrangeMatchDto> Matches);

public sealed record ScoreLogDto(
    long OperatorId,
    string OperatorName,
    string? OperatorAvatar,
    int Action,
    int ScoreA,
    int ScoreB,
    int? PrevScoreA,
    int? PrevScoreB,
    DateTime Time);

public sealed record GameMatchItemDto(
    long MatchId,
    int Format,
    string? TeamAFormatName,
    string? TeamBFormatName,
    List<long> TeamA,
    List<long> TeamB,
    List<string> TeamANames,
    List<string> TeamBNames,
    int ScoreA,
    int ScoreB,
    int Winner,
    bool Settled,
    long? RefereeId,
    string? RefereeName,
    List<ScoreLogDto> ScoreLogs);

public sealed record GameMatchesDto(
    long GameId,
    int Status,
    int? SchemeId,
    string? SchemeName,
    int FinishedCount,
    int TotalCount,
    List<GameMatchItemDto> Matches);

public sealed record UploadResult(string Url);

public sealed record StatsOverviewDto(
    long TotalUsers,
    long TotalGames,
    long TotalMatches,
    long TotalRegistrations,
    List<DayCountDto> Last7Days,
    List<BucketCountDto> RatingBuckets,
    Dictionary<string, bool> Visibility);

public sealed record DayCountDto(string Date, long Count);

public sealed record BucketCountDto(string Label, long Count);

public sealed record DashboardConfigDto(
    bool ShowUsers,
    bool ShowGames,
    bool ShowMatches,
    bool ShowRegistrations,
    bool ShowLast7,
    bool ShowRating,
    List<BucketItemDto> Buckets);

public sealed record BucketItemDto(long Id, string Label, int? MinRating, int? MaxRating, int Sort);

public sealed record BucketPatchDto(long? Id, string Label, int? MinRating, int? MaxRating);

public sealed record DashboardConfigPatch(
    bool? ShowUsers,
    bool? ShowGames,
    bool? ShowMatches,
    bool? ShowRegistrations,
    bool? ShowLast7,
    bool? ShowRating,
    List<BucketPatchDto>? Buckets);

public sealed record CultureTimelineDto(
    long Id,
    DateOnly EventDate,
    string Title,
    string? Description,
    string? Tag,
    string? Photos,
    long? CreatedBy,
    DateTime CreateTime,
    DateTime UpdateTime);

public sealed record CultureTimelinePayload(
    DateOnly EventDate,
    string Title,
    string? Description = null,
    string? Tag = null,
    string? Photos = null);

public sealed record RankingItemDto(
    long UserId,
    string Name,
    int Rating,
    int Win,
    int Loss,
    int Rank,
    string? Avatar);

public sealed record EloRulesDto(
    int DefaultRating,
    string Principle,
    string Formula,
    List<EloKRuleDto> KRules,
    List<EloScenarioDto> Scenarios,
    List<string> Notes,
    List<string> DoublesNotes,
    List<string> GenderNotes,
    List<string> MarginNotes);

public sealed record EloKRuleDto(
    string Games,
    int K,
    double StrongWin,
    double StrongLoss,
    double WeakWin,
    double WeakLoss);

public sealed record EloScenarioDto(
    string Scene,
    string Matchup,
    double Expect,
    double WinDelta,
    double LossDelta,
    bool PerPlayer,
    string Note);

public sealed record EloSimulateRequest(
    int MaleCount = 2,
    int FemaleCount = 2,
    List<int>? Ratings = null,
    int? SchemeId = null,
    int? Format = null,
    bool RoundRobin = false,
    int GamesPlayed = 0,
    List<int>? Winners = null,
    int? Category = null);

public sealed record EloSimPlayerDto(
    long Id,
    int Gender,
    string Label,
    int Rating,
    int FinalRating,
    int GamesPlayed,
    int KFactor);

public sealed record EloSimSideDto(
    long Id,
    string Label,
    int RatingBefore,
    int Delta,
    int RatingAfter,
    int KFactor,
    double Expected);

public sealed record EloSimMatchDto(
    int Format,
    string FormatName,
    int Winner,
    List<EloSimSideDto> TeamA,
    List<EloSimSideDto> TeamB,
    double ExpectedA,
    double ExpectedB);

public sealed record EloSimulateDto(
    int SchemeId,
    string SchemeName,
    List<EloSimPlayerDto> Players,
    List<EloSimMatchDto> Matches);

public sealed record NoticeMediaDto(string MediaType, string MediaUrl);

public sealed record CultureTimelineSettingsDto(string Items);

public sealed record CourtDto(
    long Id,
    string Name,
    string? Address,
    decimal? Lat,
    decimal? Lng,
    int Sort,
    int Enabled,
    DateTime CreateTime,
    DateTime UpdateTime);

public sealed record CourtAdminDto(
    long Id,
    string Name,
    string? Address,
    decimal? Lat,
    decimal? Lng,
    int Sort,
    int Enabled,
    DateTime CreateTime,
    DateTime UpdateTime,
    int GameCount,
    int TournamentCount);

public sealed record CourtPayload(
    string Name,
    string? Address = null,
    decimal? Lat = null,
    decimal? Lng = null,
    int Sort = 0,
    int Enabled = 1);

public sealed record VerificationQuestionDto(
    long Id,
    string Question,
    string Answer,
    int Enabled,
    DateTime CreateTime,
    DateTime UpdateTime);

public sealed record PublicVerificationQuestionDto(
    long Id,
    string Question,
    int Enabled);

public sealed record VerificationQuestionPayload(
    string Question,
    string Answer,
    int Enabled = 1);

public sealed record AnswerSubmitRequest(long QuestionId, string Answer);

public sealed record AnswerSubmitResult(bool Correct, bool Verified);

public sealed record VisitLogDto(
    long Id,
    string Ip,
    long? UserId,
    string? UserName,
    string Path,
    string Method,
    string UserAgent,
    string Referer,
    DateTime CreateTime);

public sealed record TournamentMemberDto(long UserId, string Name, string? Avatar, int Gender);

public sealed record TournamentForm(
    string Title,
    string? Location = null,
    long? CourtId = null,
    DateOnly? PlayDate = null,
    string? Remark = null,
    List<int>? Formats = null,
    int GroupSize = 4,
    int AdvancePerGroup = 1,
    int MaxEntries = 64,
    int GroupRounds = 0,
    int KnockoutRounds = 0);

public sealed record TournamentEntryRequest(
    int Format,
    long? PartnerId = null,
    string? Contact = null);

public sealed record TournamentScoreRequest(int Winner, int? ScoreA = null, int? ScoreB = null);

public sealed record TournamentSimulateRequest(
    long? TournamentId = null,
    List<int>? Formats = null,
    int GroupSize = 4,
    int AdvancePerGroup = 1,
    int EntryCount = 8,
    int GroupRounds = 0,
    int KnockoutRounds = 0);

public sealed record RotationPlayerInput(long UserId, int Gender, int Rating, string Name);

public sealed record RotationPlanRequest(
    List<RotationPlayerInput>? Players = null,
    int Courts = 2,
    int Rounds = 1,
    int Format = 1,
    bool BalanceStrength = true,
    List<string>? CourtTypes = null,
    int? GenderRule = null);

public sealed record MatchReportRequest(
    long GameId,
    int Format,
    List<long> TeamA,
    List<long> TeamB,
    int Winner,
    int ScoreA = 0,
    int ScoreB = 0);

public sealed record MatchScoreRequest(int ScoreA, int ScoreB);

public sealed record AiChatRequest(long? ConversationId, string Message);

public sealed record AiCitation(int Index, string Title, string Doc);

public sealed record AiStreamMetaDto(
    long ConversationId,
    string Title,
    List<AiCitation> Citations,
    List<string> Tools,
    IReadOnlyList<string>? ToolResults = null);

public sealed record AiStreamDeltaDto(string Text);

public sealed record AiStreamDoneDto(long ConversationId, long? MessageId, int TotalTokens, long LatencyMs);

public sealed record AiStreamErrorDto(int Code, string Message);

public sealed record AiConversationSummaryDto(
    long Id,
    string Title,
    int MessageCount,
    DateTime? LastMessageAt,
    DateTime CreateTime);

public sealed record AiMessageItemDto(
    long Id,
    string Role,
    string Content,
    List<string> Citations,
    List<string> Tools,
    int? TotalTokens,
    int? LatencyMs,
    DateTime CreateTime);

public sealed record AiConversationDetailDto(
    AiConversationSummaryDto Conversation,
    List<AiMessageItemDto> Messages);

public sealed record AiHealthResponseDto(
    bool Enabled,
    string Provider,
    string ChatModel,
    bool ChatModelPresent,
    bool ApiKeyConfigured,
    string Status,
    long? LatencyMs,
    string Message,
    DateTime CheckedAt);
