using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>轮排试算与落库还原（简化版：按轮次蛇形配对）。</summary>
public sealed class RotationService(AppDbContext db)
{
    public async Task<object> PlanAsync(RotationPlanRequest request)
    {
        var players = await ResolvePlayersAsync(request);
        if (players.Count < 2) throw new BizException(ErrorCodes.ParamError, "至少需要 2 名球员");
        return BuildPlan(null, players, request.Courts, request.Rounds, request.Format, request.BalanceStrength);
    }

    public async Task<object> SaveForGameAsync(long gameId, long userId, RotationPlanRequest request, bool isAdmin)
    {
        var game = await db.Games.FirstOrDefaultAsync(x => x.Id == gameId)
                   ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        if (game.CreatorId != userId && !isAdmin) throw new BizException(ErrorCodes.Forbidden, "仅发起人或管理员可轮排");
        if (game.Status == 2) throw new BizException(2002, "已结束的球局不能重新轮排");

        var players = await ResolvePlayersAsync(request, gameId);
        if (players.Count < 2) throw new BizException(ErrorCodes.ParamError, "报名人数不足");

        var plan = BuildPlan(gameId, players, request.Courts, request.Rounds, request.Format, request.BalanceStrength);
        foreach (var old in await db.Matches.Where(x => x.GameId == gameId).ToListAsync()) old.Deleted = true;

        var now = DateTime.Now;
        var courtCount = Math.Clamp(request.Courts, 1, 20);
        var roundNo = 0;
        foreach (var round in plan.Rounds)
        {
            roundNo++;
            var matchNo = 0;
            foreach (var match in round.Matches)
            {
                db.Matches.Add(new MatchGame
                {
                    GameId = gameId,
                    Format = match.Format,
                    RoundNo = roundNo,
                    Court = ++matchNo % courtCount == 0 ? courtCount : matchNo % courtCount,
                    TeamA = string.Join(',', match.TeamA.Select(x => x.UserId)),
                    TeamB = string.Join(',', match.TeamB.Select(x => x.UserId)),
                    ScoreA = 0, ScoreB = 0, Winner = 0, SettleStatus = 0,
                    CreateTime = now, UpdateTime = now,
                });
            }
        }
        game.Status = 1;
        game.UpdateTime = now;
        await db.SaveChangesAsync();
        return plan;
    }

    public async Task<object?> GetForGameAsync(long gameId)
    {
        var game = await db.Games.FirstOrDefaultAsync(x => x.Id == gameId)
                   ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        var matches = await db.Matches.Where(x => x.GameId == gameId)
            .OrderBy(x => x.RoundNo).ThenBy(x => x.Court).ToListAsync();
        if (matches.Count == 0) return null;

        var ids = matches.SelectMany(x => ParseIds(x.TeamA).Concat(ParseIds(x.TeamB))).Distinct().ToList();
        var users = await db.Users.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x);
        var rounds = matches.GroupBy(x => x.RoundNo).OrderBy(x => x.Key).Select(g => new
        {
            roundNo = g.Key,
            matches = g.Select(m => new
            {
                matchId = m.Id,
                court = m.Court,
                format = m.Format,
                teamA = PlayerDtos(ParseIds(m.TeamA), users),
                teamB = PlayerDtos(ParseIds(m.TeamB), users),
                scoreA = m.ScoreA,
                scoreB = m.ScoreB,
                winner = m.Winner,
            }).ToList(),
        }).ToList();
        return new { gameId = game.Id, courts = game.CourtCount, rounds };
    }

    private async Task<List<RotationPlayerInput>> ResolvePlayersAsync(RotationPlanRequest request, long? gameId = null)
    {
        if (request.Players is { Count: > 0 }) return request.Players;
        if (!gameId.HasValue) return [];
        var users = await (from r in db.Registrations
                           join u in db.Users on r.UserId equals u.Id
                           where r.GameId == gameId.Value
                           orderby u.Rating descending, u.Id
                           select u).ToListAsync();
        return users.Select(x => new RotationPlayerInput(x.Id, x.Gender, x.Rating, x.Name)).ToList();
    }

    private static RotationPlanDto BuildPlan(long? gameId, List<RotationPlayerInput> players,
        int courts, int rounds, int format, bool balance)
    {
        var ordered = balance
            ? players.OrderByDescending(x => x.Rating).ToList()
            : players.OrderBy(_ => Random.Shared.Next()).ToList();
        var teamSize = format == 1 ? 1 : 2;
        var teams = new List<List<RotationPlayerInput>>();
        if (teamSize == 1)
        {
            teams = ordered.Select(x => new List<RotationPlayerInput> { x }).ToList();
        }
        else
        {
            var males = ordered.Where(x => x.Gender == 1).ToList();
            var females = ordered.Where(x => x.Gender == 2).ToList();
            if (format == 4)
            {
                for (var i = 0; i < Math.Min(males.Count, females.Count); i++) teams.Add([males[i], females[i]]);
            }
            else
            {
                var same = format == 2 ? males : females;
                for (var i = 0; i + 1 < same.Count; i += 2) teams.Add([same[i], same[i + 1]]);
            }
        }
        if (teams.Count < 2) throw new BizException(ErrorCodes.ParamError, "可编排队伍不足");

        var roundCount = Math.Clamp(rounds, 1, Math.Max(1, teams.Count - 1));
        var courtCount = Math.Clamp(courts, 1, 20);
        var roundBoards = new List<RotationRoundDto>();
        for (var r = 0; r < roundCount; r++)
        {
            var matches = new List<RotationMatchDto>();
            var offset = r % teams.Count;
            for (var i = 0; i < teams.Count / 2; i++)
            {
                var a = teams[(offset + i) % teams.Count];
                var b = teams[(offset + teams.Count - 1 - i) % teams.Count];
                matches.Add(new RotationMatchDto(
                    i % courtCount + 1,
                    a.Count == 1 ? 1 : a.Select(x => x.Gender).Distinct().Count() > 1 ? 4 : a[0].Gender == 1 ? 2 : 3,
                    a, b, 0, 0, 0));
            }
            roundBoards.Add(new RotationRoundDto(r + 1, matches));
        }
        return new RotationPlanDto(gameId, courtCount, roundBoards,
            players.Select(x => new { userId = x.UserId, played = roundCount, win = 0, loss = 0 }).ToList());
    }

    private sealed record RotationMatchDto(
        int Court, int Format, List<RotationPlayerInput> TeamA, List<RotationPlayerInput> TeamB,
        int ScoreA, int ScoreB, int Winner);

    private sealed record RotationRoundDto(int RoundNo, List<RotationMatchDto> Matches);

    private sealed record RotationPlanDto(
        long? GameId, int Courts, List<RotationRoundDto> Rounds, object Stats);

    private static List<object> PlayerDtos(List<long> ids, Dictionary<long, UserEntity> users) =>
        ids.Where(users.ContainsKey).Select(id => (object)new
        {
            userId = id,
            name = users[id].Name,
            nickname = users[id].Nickname,
            gender = users[id].Gender,
            rating = users[id].Rating,
        }).ToList();

    private static List<long> ParseIds(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => long.TryParse(x.Trim(), out var id) ? id : 0)
                .Where(x => x > 0).ToList();
}
