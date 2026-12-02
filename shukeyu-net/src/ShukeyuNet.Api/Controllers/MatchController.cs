using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("matches")]
public sealed class MatchController(MatchService service, CurrentUser current) : ControllerBase
{
    [Authorize]
    [HttpPost]
    public ApiResponse<object> Report([FromBody] MatchReportRequest request) =>
        ApiResponse<object>.Ok(service.ReportAsync(current.Require(), request).Result);

    [Authorize]
    [HttpPut("{id:long}/score")]
    public async Task<ApiResponse<object>> Score(long id, [FromBody] MatchScoreRequest request) =>
        ApiResponse<object>.Ok(await service.ScoreAsync(current.Require(), id, request));
}

[ApiController]
[Route("me")]
public sealed class MyHistoryController(AppDbContext db, CurrentUser current) : ControllerBase
{
    [Authorize]
    [HttpGet("matches")]
    public async Task<ApiResponse<List<MyMatchItemDto>>> Matches()
    {
        var userId = current.Require();
        var mine = await db.Matches
            .Where(x => x.SettleStatus == 1)
            .OrderByDescending(x => x.SettleTime)
            .ToListAsync();
        mine = mine.Where(x => Contains(x.TeamA, userId) || Contains(x.TeamB, userId)).ToList();

        var gameIds = mine.Select(x => x.GameId).Distinct().ToList();
        var userIds = mine.SelectMany(x => ParseIds(x.TeamA).Concat(ParseIds(x.TeamB)))
            .Append(userId).Distinct().ToList();
        var users = await db.Users.Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id);
        var games = await db.Games.Where(x => gameIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id);
        var histories = await db.RatingHistories.Where(x => x.UserId == userId).ToListAsync();
        var historyByMatch = histories.GroupBy(x => x.MatchId)
            .ToDictionary(x => x.Key, x => x.First());

        var result = mine.Select(m =>
        {
            var inA = Contains(m.TeamA, userId);
            var myTeam = inA ? m.TeamA : m.TeamB;
            var oppTeam = inA ? m.TeamB : m.TeamA;
            var winner = m.Winner;
            int? myWin = winner == 0 ? null : (inA ? winner == 1 : winner == 2) ? 1 : 0;
            var teammates = new List<PlayerBriefDto> { ToBrief(users.GetValueOrDefault(userId), userId) };
            teammates.AddRange(ParseIds(myTeam).Where(id => id != userId)
                .Select(id => ToBrief(users.GetValueOrDefault(id), id)));
            var opponents = ParseIds(oppTeam).Select(id => ToBrief(users.GetValueOrDefault(id), id)).ToList();
            var game = games.GetValueOrDefault(m.GameId);
            historyByMatch.TryGetValue(m.Id, out var history);
            return new MyMatchItemDto(
                m.Id, m.GameId, game?.Title ?? "(未知球局)", game?.PlayDate, m.Format,
                inA ? m.ScoreA : m.ScoreB, inA ? m.ScoreB : m.ScoreA, myWin, true,
                teammates, opponents, history?.Delta, history?.RatingAfter, m.SettleTime);
        }).ToList();
        return ApiResponse<List<MyMatchItemDto>>.Ok(result);
    }

    [Authorize]
    [HttpGet("rating-history")]
    public async Task<ApiResponse<List<RatingHistoryItemDto>>> RatingHistory()
    {
        var userId = current.Require();
        var rows = await db.RatingHistories.Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreateTime).ToListAsync();
        return ApiResponse<List<RatingHistoryItemDto>>.Ok(rows.Select(x => new RatingHistoryItemDto(
            x.Id, x.UserId, x.MatchId, x.Category, x.RatingBefore, x.RatingAfter, x.Delta,
            x.KFactor, x.Expected, x.MarginDelta, x.GenderAdjust, x.CreateTime, x.Deleted)).ToList());
    }

    private static PlayerBriefDto ToBrief(UserEntity? user, long fallbackId) => user is null
        ? new PlayerBriefDto("未知", null)
        : new PlayerBriefDto(user.Name ?? "未知", user.Avatar);

    private static bool Contains(string csv, long id) => ParseIds(csv).Contains(id);

    private static List<long> ParseIds(string? csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? []
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(x => long.TryParse(x, out _)).Select(long.Parse).ToList();
}
