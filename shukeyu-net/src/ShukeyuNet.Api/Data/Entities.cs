using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ShukeyuNet.Api.Data;

public interface ISoftDelete
{
    bool Deleted { get; set; }
}

[Table("user")]
public sealed class UserEntity : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }

    [Column("account")] public string? Account { get; set; }
    [Column("wx_openid")] public string? WxOpenid { get; set; }
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("nickname")] public string? Nickname { get; set; }
    [Column("gender")] public int Gender { get; set; }
    [Column("password_hash")] public string? PasswordHash { get; set; }
    [Column("avatar")] public string? Avatar { get; set; }
    [Column("rating")] public int Rating { get; set; } = 1200;
    [Column("games_played")] public int GamesPlayed { get; set; }
    [Column("win_count")] public int WinCount { get; set; }
    [Column("loss_count")] public int LossCount { get; set; }
    [Column("rating_singles")] public int RatingSingles { get; set; } = 1200;
    [Column("singles_win")] public int SinglesWin { get; set; }
    [Column("singles_loss")] public int SinglesLoss { get; set; }
    [Column("singles_played")] public int SinglesPlayed { get; set; }
    [Column("rating_doubles")] public int RatingDoubles { get; set; } = 1200;
    [Column("doubles_win")] public int DoublesWin { get; set; }
    [Column("doubles_loss")] public int DoublesLoss { get; set; }
    [Column("doubles_played")] public int DoublesPlayed { get; set; }
    [Column("rating_mixed")] public int RatingMixed { get; set; } = 1200;
    [Column("mixed_win")] public int MixedWin { get; set; }
    [Column("mixed_loss")] public int MixedLoss { get; set; }
    [Column("mixed_played")] public int MixedPlayed { get; set; }
    [Column("is_verified")] public bool IsVerified { get; set; }
    [Column("name_display")] public int NameDisplay { get; set; } = 1;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("role")]
public sealed class Role
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("code")] public string Code { get; set; } = string.Empty;
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("sort")] public int Sort { get; set; }
}

[Table("permission")]
public sealed class Permission
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("code")] public string Code { get; set; } = string.Empty;
    [Column("name")] public string Name { get; set; } = string.Empty;
}

[Table("user_role")]
public sealed class UserRole
{
    [Column("user_id")] public long UserId { get; set; }
    [Column("role_id")] public long RoleId { get; set; }
}

[Table("role_permission")]
public sealed class RolePermission
{
    [Column("role_id")] public long RoleId { get; set; }
    [Column("permission_id")] public long PermissionId { get; set; }
}

[Table("game")]
public sealed class GameEntity : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("title")] public string Title { get; set; } = string.Empty;
    [Column("mode")] public int Mode { get; set; }
    [Column("location")] public string? Location { get; set; }
    [Column("remark")] public string? Remark { get; set; }
    [Column("court_id")] public long? CourtId { get; set; }
    [Column("play_date")] public DateOnly? PlayDate { get; set; }
    [Column("start_time")] public TimeSpan? StartTime { get; set; }
    [Column("end_time")] public TimeSpan? EndTime { get; set; }
    [Column("max_players")] public int MaxPlayers { get; set; } = 12;
    [Column("court_count")] public int CourtCount { get; set; } = 2;
    [Column("status")] public int Status { get; set; }
    [Column("scheme_id")] public int? SchemeId { get; set; }
    [Column("cover")] public string? Cover { get; set; }
    [Column("hidden")] public bool Hidden { get; set; }
    [Column("is_verified")] public bool IsVerified { get; set; }
    [Column("creator_id")] public long CreatorId { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("registration")]
public sealed class Registration : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("game_id")] public long GameId { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("gender")] public int Gender { get; set; }
    [Column("rating")] public int Rating { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("match_game")]
public sealed class MatchGame : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("game_id")] public long GameId { get; set; }
    [Column("format")] public int Format { get; set; }
    [Column("round_no")] public int RoundNo { get; set; }
    [Column("court")] public int Court { get; set; }
    [Column("team_a")] public string TeamA { get; set; } = string.Empty;
    [Column("team_b")] public string TeamB { get; set; } = string.Empty;
    [Column("score_a")] public int ScoreA { get; set; }
    [Column("score_b")] public int ScoreB { get; set; }
    [Column("winner")] public int Winner { get; set; }
    [Column("settle_status")] public int SettleStatus { get; set; }
    [Column("settle_time")] public DateTime? SettleTime { get; set; }
    [Column("referee_id")] public long? RefereeId { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("culture_info")]
public sealed class CultureInfo
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.None)]
    public long Id { get; set; } = 1;
    [Column("enabled")] public int Enabled { get; set; }
    [Column("title")] public string Title { get; set; } = string.Empty;
    [Column("slogan")] public string Slogan { get; set; } = string.Empty;
    [Column("intro")] public string? Intro { get; set; }
    [Column("core_values")] public string? CoreValues { get; set; }
    [Column("photos")] public string? Photos { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("culture_timeline")]
public sealed class CultureTimeline : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("event_date")] public DateOnly EventDate { get; set; }
    [Column("title")] public string Title { get; set; } = string.Empty;
    [Column("description")] public string? Description { get; set; }
    [Column("tag")] public string? Tag { get; set; }
    [Column("photos")] public string? Photos { get; set; }
    [Column("created_by")] public long? CreatedBy { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("dashboard_config")]
public sealed class DashboardConfig
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.None)]
    public long Id { get; set; } = 1;
    [Column("show_users")] public bool ShowUsers { get; set; } = true;
    [Column("show_games")] public bool ShowGames { get; set; } = true;
    [Column("show_matches")] public bool ShowMatches { get; set; } = true;
    [Column("show_registrations")] public bool ShowRegistrations { get; set; } = true;
    [Column("show_last7")] public bool ShowLast7 { get; set; } = true;
    [Column("show_rating")] public bool ShowRating { get; set; } = true;
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("elo_bucket")]
public sealed class EloBucket : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("label")] public string Label { get; set; } = string.Empty;
    [Column("min_rating")] public int? MinRating { get; set; }
    [Column("max_rating")] public int? MaxRating { get; set; }
    [Column("sort")] public int Sort { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("gear_item")]
public sealed class GearItem : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("category")] public string Category { get; set; } = string.Empty;
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("brand")] public string? Brand { get; set; }
    [Column("model")] public string? Model { get; set; }
    [Column("sku_code")] public string? SkuCode { get; set; }
    [Column("series")] public string? Series { get; set; }
    [Column("origin_place")] public string? OriginPlace { get; set; }
    [Column("description")] public string? Description { get; set; }
    [Column("price")] public string? Price { get; set; }
    [Column("link")] public string? Link { get; set; }
    [Column("photos")] public string? Photos { get; set; }
    [Column("sort")] public int Sort { get; set; }
    [Column("tile_size")] public string TileSize { get; set; } = "1x1";
    [Column("enabled")] public bool Enabled { get; set; } = true;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("user_gear_item")]
public sealed class UserGearItem : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("category")] public string Category { get; set; } = string.Empty;
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("brand")] public string? Brand { get; set; }
    [Column("model")] public string? Model { get; set; }
    [Column("description")] public string? Description { get; set; }
    [Column("price")] public string? Price { get; set; }
    [Column("link")] public string? Link { get; set; }
    [Column("photos")] public string? Photos { get; set; }
    [Column("source")] public string Source { get; set; } = "custom";
    [Column("source_gear_id")] public long? SourceGearId { get; set; }
    [Column("sort")] public int Sort { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("user_gear_photo")]
public sealed class UserGearPhoto : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("url")] public string Url { get; set; } = string.Empty;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("court")]
public sealed class Court
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("address")] public string? Address { get; set; }
    [Column("lat")] public decimal? Lat { get; set; }
    [Column("lng")] public decimal? Lng { get; set; }
    [Column("sort")] public int Sort { get; set; }
    [Column("enabled")] public bool Enabled { get; set; } = true;
    [Column("open_time")] public TimeSpan OpenTime { get; set; } = new(8, 0, 0);
    [Column("close_time")] public TimeSpan CloseTime { get; set; } = new(22, 0, 0);
    [Column("slot_minutes")] public int SlotMinutes { get; set; } = 60;
    [Column("booking_enabled")] public bool BookingEnabled { get; set; } = true;
    [Column("booking_days_ahead")] public int BookingDaysAhead { get; set; } = 7;
    [Column("delete_flag")] public bool DeleteFlag { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("court_booking")]
public sealed class CourtBooking : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("court_id")] public long CourtId { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("booking_date")] public DateOnly BookingDate { get; set; }
    [Column("start_time")] public TimeSpan StartTime { get; set; }
    [Column("end_time")] public TimeSpan EndTime { get; set; }
    [Column("contact")] public string? Contact { get; set; }
    [Column("remark")] public string? Remark { get; set; }
    [Column("active_marker")] public long? ActiveMarker { get; set; } = 1;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("fee_plan")]
public sealed class FeePlan : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("amount")] public decimal Amount { get; set; }
    [Column("period_start")] public DateOnly PeriodStart { get; set; }
    [Column("period_end")] public DateOnly PeriodEnd { get; set; }
    [Column("remark")] public string? Remark { get; set; }
    [Column("enabled")] public bool Enabled { get; set; } = true;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("fee_record")]
public sealed class FeeRecord : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("category")] public string Category { get; set; } = "DUES";
    [Column("plan_id")] public long? PlanId { get; set; }
    [Column("game_id")] public long? GameId { get; set; }
    [Column("title")] public string Title { get; set; } = string.Empty;
    [Column("amount")] public decimal Amount { get; set; }
    [Column("status")] public int Status { get; set; }
    [Column("paid_method")] public string? PaidMethod { get; set; }
    [Column("paid_time")] public DateTime? PaidTime { get; set; }
    [Column("operator_id")] public long? OperatorId { get; set; }
    [Column("remark")] public string? Remark { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("operation_log")]
public sealed class OperationLog
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("user_id")] public long? UserId { get; set; }
    [Column("module")] public string Module { get; set; } = string.Empty;
    [Column("operation")] public string Operation { get; set; } = string.Empty;
    [Column("method")] public string Method { get; set; } = string.Empty;
    [Column("path")] public string Path { get; set; } = string.Empty;
    [Column("parameters")] public string? Parameters { get; set; }
    [Column("result")] public string? Result { get; set; }
    [Column("success")] public bool Success { get; set; } = true;
    [Column("error_message")] public string? ErrorMessage { get; set; }
    [Column("ip")] public string? Ip { get; set; }
    [Column("duration_ms")] public long DurationMs { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("verification_question")]
public sealed class VerificationQuestion : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("question")] public string Question { get; set; } = string.Empty;
    [Column("answer")] public string Answer { get; set; } = string.Empty;
    [Column("enabled")] public bool Enabled { get; set; } = true;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("visit_log")]
public sealed class VisitLog
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("ip")] public string Ip { get; set; } = string.Empty;
    [Column("user_id")] public long? UserId { get; set; }
    [Column("method")] public string Method { get; set; } = "GET";
    [Column("path")] public string Path { get; set; } = string.Empty;
    [Column("user_agent")] public string UserAgent { get; set; } = string.Empty;
    [Column("referer")] public string Referer { get; set; } = string.Empty;
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("rating_history")]
public sealed class RatingHistory : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("match_id")] public long MatchId { get; set; }
    [Column("rating_before")] public int RatingBefore { get; set; }
    [Column("rating_after")] public int RatingAfter { get; set; }
    [Column("delta")] public int Delta { get; set; }
    [Column("k_factor")] public int KFactor { get; set; }
    [Column("expected")] public decimal Expected { get; set; }
    [Column("margin_delta")] public int MarginDelta { get; set; }
    [Column("gender_adjust")] public decimal GenderAdjust { get; set; }
    [Column("category")] public int Category { get; set; } = 1;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("match_score_log")]
public sealed class MatchScoreLog
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("match_id")] public long MatchId { get; set; }
    [Column("game_id")] public long GameId { get; set; }
    [Column("operator_id")] public long OperatorId { get; set; }
    [Column("action")] public int Action { get; set; }
    [Column("score_a")] public int ScoreA { get; set; }
    [Column("score_b")] public int ScoreB { get; set; }
    [Column("prev_score_a")] public int? PrevScoreA { get; set; }
    [Column("prev_score_b")] public int? PrevScoreB { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("tournament")]
public sealed class Tournament : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("title")] public string Title { get; set; } = string.Empty;
    [Column("location")] public string? Location { get; set; }
    [Column("court_id")] public long? CourtId { get; set; }
    [Column("play_date")] public DateOnly? PlayDate { get; set; }
    [Column("remark")] public string? Remark { get; set; }
    [Column("format_list")] public string FormatList { get; set; } = "1,2,3,4";
    [Column("group_size")] public int GroupSize { get; set; } = 4;
    [Column("advance_per_group")] public int AdvancePerGroup { get; set; } = 1;
    [Column("max_entries")] public int MaxEntries { get; set; } = 64;
    [Column("group_rounds")] public int GroupRounds { get; set; }
    [Column("knockout_rounds")] public int KnockoutRounds { get; set; }
    [Column("status")] public int Status { get; set; }
    [Column("champion_entry_id")] public long? ChampionEntryId { get; set; }
    [Column("runner_up_entry_id")] public long? RunnerUpEntryId { get; set; }
    [Column("third_entry_id")] public long? ThirdEntryId { get; set; }
    [Column("fourth_entry_id")] public long? FourthEntryId { get; set; }
    [Column("creator_id")] public long CreatorId { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("tournament_entry")]
public sealed class TournamentEntry : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("tournament_id")] public long TournamentId { get; set; }
    [Column("format")] public int Format { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("partner_id")] public long? PartnerId { get; set; }
    [Column("contact")] public string? Contact { get; set; }
    [Column("seed_no")] public int? SeedNo { get; set; }
    [Column("group_id")] public long? GroupId { get; set; }
    [Column("group_no")] public string? GroupNo { get; set; }
    [Column("group_win")] public int GroupWin { get; set; }
    [Column("group_loss")] public int GroupLoss { get; set; }
    [Column("group_point_diff")] public int GroupPointDiff { get; set; }
    [Column("group_rank")] public int? GroupRank { get; set; }
    [Column("advance")] public bool Advance { get; set; }
    [Column("status")] public int Status { get; set; }
    [Column("eliminated_stage")] public int? EliminatedStage { get; set; }
    [Column("final_rank")] public int? FinalRank { get; set; }
    [Column("active_marker")] public long? ActiveMarker { get; set; } = 1;
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("tournament_group")]
public sealed class TournamentGroup
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("tournament_id")] public long TournamentId { get; set; }
    [Column("format")] public int Format { get; set; }
    [Column("group_no")] public string GroupNo { get; set; } = string.Empty;
    [Column("seq")] public int Seq { get; set; }
    [Column("entry_count")] public int EntryCount { get; set; }
    [Column("status")] public int Status { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("tournament_match")]
public sealed class TournamentMatch
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("tournament_id")] public long TournamentId { get; set; }
    [Column("format")] public int Format { get; set; }
    [Column("group_id")] public long? GroupId { get; set; }
    [Column("stage")] public int Stage { get; set; }
    [Column("round_no")] public int RoundNo { get; set; }
    [Column("round_size")] public int RoundSize { get; set; }
    [Column("match_no")] public int MatchNo { get; set; }
    [Column("court")] public int? Court { get; set; }
    [Column("team_a")] public long? TeamA { get; set; }
    [Column("team_b")] public long? TeamB { get; set; }
    [Column("winner")] public int Winner { get; set; }
    [Column("score_a")] public short? ScoreA { get; set; }
    [Column("score_b")] public short? ScoreB { get; set; }
    [Column("referee_id")] public long? RefereeId { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("ai_conversation")]
public sealed class AiConversation : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("title")] public string Title { get; set; } = string.Empty;
    [Column("message_count")] public int MessageCount { get; set; }
    [Column("last_message_at")] public DateTime? LastMessageAt { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}

[Table("ai_message")]
public sealed class AiMessage
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("conversation_id")] public long ConversationId { get; set; }
    [Column("user_id")] public long UserId { get; set; }
    [Column("role")] public string Role { get; set; } = string.Empty;
    [Column("content")] public string Content { get; set; } = string.Empty;
    [Column("citations")] public string? Citations { get; set; }
    [Column("tools")] public string? Tools { get; set; }
    [Column("total_tokens")] public int TotalTokens { get; set; }
    [Column("latency_ms")] public int LatencyMs { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("ai_usage_log")]
public sealed class AiUsageLog
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("user_id")] public long? UserId { get; set; }
    [Column("scene")] public string Scene { get; set; } = string.Empty;
    [Column("provider")] public string? Provider { get; set; }
    [Column("model")] public string? Model { get; set; }
    [Column("prompt_tokens")] public int PromptTokens { get; set; }
    [Column("completion_tokens")] public int CompletionTokens { get; set; }
    [Column("total_tokens")] public int TotalTokens { get; set; }
    [Column("latency_ms")] public int LatencyMs { get; set; }
    [Column("success")] public bool Success { get; set; } = true;
    [Column("error_type")] public string? ErrorType { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
}

[Table("mcp_match")]
public sealed class McpMatch : ISoftDelete
{
    [Key, Column("id"), DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }
    [Column("name")] public string Name { get; set; } = string.Empty;
    [Column("start_date")] public DateOnly? StartDate { get; set; }
    [Column("place")] public string? Place { get; set; }
    [Column("deadline")] public DateOnly? Deadline { get; set; }
    [Column("fee")] public string? Fee { get; set; }
    [Column("organizer")] public string? Organizer { get; set; }
    [Column("link")] public string? Link { get; set; }
    [Column("source")] public string? Source { get; set; }
    [Column("deleted")] public bool Deleted { get; set; }
    [Column("create_time")] public DateTime CreateTime { get; set; }
    [Column("update_time")] public DateTime UpdateTime { get; set; }
}
