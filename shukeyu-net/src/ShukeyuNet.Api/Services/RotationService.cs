using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>轮排试算与落库还原；算法移植自 Java RotationEngine。</summary>
public sealed class RotationService(AppDbContext db)
{
    private const int Restarts = 60;
    private const double WeightPartner = 3.0;
    private const double WeightOpponent = 1.0;
    private const double WeightImbalance = 4.0;

    public async Task<object> PlanAsync(RotationPlanRequest request)
    {
        var players = await ResolvePlayersAsync(request);
        if (players.Count < 2) throw new BizException(ErrorCodes.ParamError, "至少需要 2 名球员");
        return BuildPlan(null, players, request);
    }

    public async Task<object> SaveForGameAsync(long gameId, long userId, RotationPlanRequest request, bool isAdmin)
    {
        var game = await db.Games.FirstOrDefaultAsync(x => x.Id == gameId)
                   ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        if (game.CreatorId != userId && !isAdmin) throw new BizException(ErrorCodes.Forbidden, "仅发起人或管理员可轮排");
        if (game.Status == 2) throw new BizException(2002, "已结束的球局不能重新轮排");

        var players = await ResolvePlayersAsync(request, gameId);
        if (players.Count < 2) throw new BizException(ErrorCodes.ParamError, "报名人数不足");

        var plan = BuildPlan(gameId, players, request);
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
        var users = await db.Users.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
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

    private sealed record CourtTypes(bool Mixed, bool Men, bool Women, bool Any)
    {
        public static CourtTypes FromLegacy(int rule) => rule switch
        {
            1 => new CourtTypes(false, true, false, false),
            2 => new CourtTypes(false, false, true, false),
            3 => new CourtTypes(true, false, false, false),
            4 => new CourtTypes(false, true, true, false),
            5 => new CourtTypes(true, true, true, false),
            _ => new CourtTypes(false, false, false, true),
        };

        public static CourtTypes Parse(List<string>? names)
        {
            if (names is null || names.Count == 0) return new CourtTypes(false, false, false, false);
            var mixed = false; var men = false; var women = false; var any = false;
            foreach (var raw in names)
            {
                switch (raw?.Trim().ToLowerInvariant())
                {
                    case "mixed": mixed = true; break;
                    case "men": men = true; break;
                    case "women": women = true; break;
                    case "any": any = true; break;
                }
            }
            return new CourtTypes(mixed, men, women, any);
        }

        public bool IsEmpty => !Mixed && !Men && !Women && !Any;
        public IEnumerable<string> Ordered()
        {
            if (Mixed) yield return "mixed";
            if (Men) yield return "men";
            if (Women) yield return "women";
            if (Any) yield return "any";
        }
    }

    private sealed record CourtPlan(int Mixed, int Men, int Women, int Any)
    {
        public int Total => Mixed + Men + Women + Any;
        public int FemaleNeed => 2 * Mixed + 4 * Women;
    }

    private sealed record RotationMatch(int Court, int Format, List<RotationPlayerInput> TeamA,
        List<RotationPlayerInput> TeamB, double ExpectedA);
    private sealed record RotationRound(int RoundNo, List<RotationMatch> Matches, List<long> Resting);
    private sealed record RotationPlanDto(long? GameId, int Courts, List<RotationRound> Rounds, object Stats);

    private static RotationPlanDto BuildPlan(long? gameId, List<RotationPlayerInput> players, RotationPlanRequest request)
    {
        var format = request.Format;
        var perMatch = format == 1 ? 2 : 4;
        if (players.Count < perMatch)
            throw new BizException(ErrorCodes.ParamError, $"人数不足，至少需要 {perMatch} 人才能开始轮排");
        if (request.Courts < 1 || request.Courts > 20)
            throw new BizException(ErrorCodes.ParamError, "一次最多开 20 片场地");
        if (request.Rounds < 1 || request.Rounds > 30)
            throw new BizException(ErrorCodes.ParamError, "一次最多排 30 轮");

        var want = perMatch == 4
            ? (request.CourtTypes is { Count: > 0 }
                ? CourtTypes.Parse(request.CourtTypes)
                : CourtTypes.FromLegacy(request.GenderRule ?? 0))
            : new CourtTypes(false, false, false, true);
        if (want.IsEmpty) want = new CourtTypes(false, false, false, true);

        var males = players.Count(x => x.Gender == 1);
        var females = players.Count - males;
        var upper = Math.Min(request.Courts, players.Count / perMatch);
        var plan = AllocateCourts(want, males, females, upper);
        if (plan.Total < 1)
            throw new BizException(ErrorCodes.ParamError,
                $"当前男 {males} 人、女 {females} 人，无法按所选场地类型开赛");

        var byId = players.ToDictionary(x => x.UserId);
        var playCount = players.ToDictionary(x => x.UserId, _ => 0);
        var restCount = players.ToDictionary(x => x.UserId, _ => 0);
        var lastRound = players.ToDictionary(x => x.UserId, _ => 0);
        var partnerHistory = new Dictionary<string, int>();
        var opponentHistory = new Dictionary<string, int>();

        var rounds = new List<RotationRound>();
        for (var r = 1; r <= request.Rounds; r++)
        {
            var picked = PickPlayers(players, plan, playCount, lastRound);
            var matches = BuildMatches(picked, plan, perMatch, format,
                request.BalanceStrength, partnerHistory, opponentHistory, byId);
            var pickedIds = picked.Select(x => x.UserId).ToHashSet();
            foreach (var p in picked) { playCount[p.UserId]++; lastRound[p.UserId] = r; }
            foreach (var p in players.Where(p => !pickedIds.Contains(p.UserId))) restCount[p.UserId]++;
            foreach (var m in matches)
            {
                RecordPairs(partnerHistory, m.TeamA.Select(x => x.UserId).ToList());
                RecordPairs(partnerHistory, m.TeamB.Select(x => x.UserId).ToList());
                foreach (var a in m.TeamA)
                foreach (var b in m.TeamB)
                    Bump(opponentHistory, PairKey(a.UserId, b.UserId));
            }
            rounds.Add(new RotationRound(r, matches,
                players.Where(x => !pickedIds.Contains(x.UserId)).Select(x => x.UserId).ToList()));
        }

        var stats = players.Select(p => new
        {
            userId = p.UserId,
            label = p.Name,
            gender = p.Gender,
            rating = p.Rating,
            playCount = playCount[p.UserId],
            restCount = restCount[p.UserId],
        }).ToList();
        return new RotationPlanDto(gameId, request.Courts, rounds, stats);
    }

    private static CourtPlan AllocateCourts(CourtTypes want, int males, int females, int maxCourts)
    {
        var left = Math.Max(0, maxCourts);
        var mixed = 0; var men = 0; var women = 0; var any = 0;
        var restMale = males; var restFemale = females;
        foreach (var type in want.Ordered())
        {
            if (left <= 0) break;
            switch (type)
            {
                case "mixed" when restMale >= 2 && restFemale >= 2:
                    mixed++; left--; restMale -= 2; restFemale -= 2; break;
                case "men" when restMale >= 4:
                    men++; left--; restMale -= 4; break;
                case "women" when restFemale >= 4:
                    women++; left--; restFemale -= 4; break;
            }
        }
        var progress = true;
        while (left > 0 && progress)
        {
            progress = false;
            foreach (var type in want.Ordered())
            {
                if (left <= 0) break;
                switch (type)
                {
                    case "mixed" when restMale >= 2 && restFemale >= 2:
                        mixed++; left--; restMale -= 2; restFemale -= 2; progress = true; break;
                    case "men" when restMale >= 4:
                        men++; left--; restMale -= 4; progress = true; break;
                    case "women" when restFemale >= 4:
                        women++; left--; restFemale -= 4; progress = true; break;
                    case "any" when restMale + restFemale >= 4:
                        any++; left--;
                        var fromMale = Math.Min(4, restMale);
                        restMale -= fromMale; restFemale -= 4 - fromMale; progress = true; break;
                }
            }
        }
        return new CourtPlan(mixed, men, women, any);
    }

    private static List<RotationPlayerInput> PickPlayers(List<RotationPlayerInput> players, CourtPlan plan,
        Dictionary<long, int> playCount, Dictionary<long, int> lastRound)
    {
        var picked = new List<RotationPlayerInput>();
        picked.AddRange(Take(players.Where(x => x.Gender == 1).ToList(), MaleNeedOf(plan), playCount, lastRound));
        picked.AddRange(Take(players.Where(x => x.Gender != 1).ToList(), plan.FemaleNeed, playCount, lastRound));
        if (plan.Any > 0)
        {
            var chosen = picked.Select(x => x.UserId).ToHashSet();
            var rest = players.Where(x => !chosen.Contains(x.UserId)).ToList();
            picked.AddRange(Take(rest, plan.Any * 4, playCount, lastRound));
        }
        return picked;
    }

    private static int MaleNeedOf(CourtPlan plan) => 2 * plan.Mixed + 4 * plan.Men;

    private static List<RotationPlayerInput> Take(List<RotationPlayerInput> pool, int need,
        Dictionary<long, int> playCount, Dictionary<long, int> lastRound)
    {
        var shuffled = pool.OrderBy(_ => Random.Shared.Next())
            .ThenBy(x => playCount.GetValueOrDefault(x.UserId))
            .ThenBy(x => lastRound.GetValueOrDefault(x.UserId)).ToList();
        return shuffled.Take(Math.Min(need, shuffled.Count)).ToList();
    }

    private static List<RotationMatch> BuildMatches(List<RotationPlayerInput> picked, CourtPlan plan,
        int perMatch, int format, bool balance, Dictionary<string, int> partnerHistory,
        Dictionary<string, int> opponentHistory, Dictionary<long, RotationPlayerInput> byId)
    {
        List<RotationMatch>? best = null;
        var bestCost = double.MaxValue;
        for (var t = 0; t < Restarts; t++)
        {
            var candidate = new List<RotationMatch>();
            if (perMatch == 4)
            {
                var males = picked.Where(x => x.Gender == 1).OrderBy(_ => Random.Shared.Next()).ToList();
                var females = picked.Where(x => x.Gender != 1).OrderBy(_ => Random.Shared.Next()).ToList();
                var maleCursor = 0; var femaleCursor = 0; var court = 1;
                for (var k = 0; k < plan.Mixed; k++)
                {
                    var group = males.Skip(maleCursor).Take(2).ToList(); maleCursor += 2;
                    group.AddRange(females.Skip(femaleCursor).Take(2)); femaleCursor += 2;
                    candidate.Add(RandomSplit(group, court++, format, "mixed", byId));
                }
                for (var k = 0; k < plan.Men; k++)
                {
                    var group = males.Skip(maleCursor).Take(4).ToList(); maleCursor += 4;
                    candidate.Add(RandomSplit(group, court++, format, "men", byId));
                }
                for (var k = 0; k < plan.Women; k++)
                {
                    var group = females.Skip(femaleCursor).Take(4).ToList(); femaleCursor += 4;
                    candidate.Add(RandomSplit(group, court++, format, "women", byId));
                }
                for (var k = 0; k < plan.Any; k++)
                {
                    var leftMale = males.Count - maleCursor;
                    var leftFemale = females.Count - femaleCursor;
                    if (leftMale + leftFemale < 4) break;
                    var fromMale = Math.Min(4, leftMale);
                    var fromFemale = 4 - fromMale;
                    var group = males.Skip(maleCursor).Take(fromMale)
                        .Concat(females.Skip(femaleCursor).Take(fromFemale)).ToList();
                    maleCursor += fromMale;
                    femaleCursor += fromFemale;
                    candidate.Add(RandomSplit(group, court++, format, "any", byId));
                }
            }
            else
            {
                var shuffled = picked.OrderBy(_ => Random.Shared.Next()).ToList();
                for (var k = 0; k < plan.Total; k++)
                {
                    var group = shuffled.Skip(k * perMatch).Take(perMatch).ToList();
                    if (group.Count < perMatch) break;
                    candidate.Add(RandomSplit(group, k + 1, format, "any", byId));
                }
            }
            var cost = Cost(candidate, partnerHistory, opponentHistory, balance);
            if (cost < bestCost) { bestCost = cost; best = candidate; }
        }
        return best ?? [];
    }

    private static RotationMatch RandomSplit(List<RotationPlayerInput> group, int court, int format,
        string rule, Dictionary<long, RotationPlayerInput> byId)
    {
        var ways = Pairings(group, rule);
        var way = ways[Random.Shared.Next(ways.Count)];
        var teamA = way[0].Select(i => group[i]).ToList();
        var teamB = way[1].Select(i => group[i]).ToList();
        return new RotationMatch(court, FormatOf(teamA, teamB, format, byId), teamA, teamB,
            Expected(teamA, teamB, byId));
    }

    private static List<int[][]> Pairings(List<RotationPlayerInput> group, string rule)
    {
        if (group.Count <= 2) return [[[0], [1]]];
        if (rule == "mixed")
        {
            var m = new List<int>(); var f = new List<int>();
            for (var i = 0; i < group.Count; i++)
                (group[i].Gender == 1 ? m : f).Add(i);
            if (m.Count == 2 && f.Count == 2)
                return [[[m[0], f[0]], [m[1], f[1]]], [[m[0], f[1]], [m[1], f[0]]]];
        }
        return [[[0, 1], [2, 3]], [[0, 2], [1, 3]], [[0, 3], [1, 2]]];
    }

    private static int FormatOf(List<RotationPlayerInput> a, List<RotationPlayerInput> b, int baseFormat,
        Dictionary<long, RotationPlayerInput> byId)
    {
        if (baseFormat == 1) return 1;
        var maleA = a.Count(x => x.Gender == 1);
        var maleB = b.Count(x => x.Gender == 1);
        if (a.Count == 2 && b.Count == 2 && maleA == 1 && maleB == 1) return 4;
        if (maleA == a.Count && maleB == b.Count) return 2;
        if (maleA == 0 && maleB == 0) return 3;
        return maleA == a.Count ? 2 : maleA == 0 ? 3 : 4;
    }

    private static double Expected(List<RotationPlayerInput> a, List<RotationPlayerInput> b,
        Dictionary<long, RotationPlayerInput> byId)
    {
        var avgA = a.Average(x => byId.TryGetValue(x.UserId, out var p) ? p.Rating : x.Rating);
        var avgB = b.Average(x => byId.TryGetValue(x.UserId, out var p) ? p.Rating : x.Rating);
        return 1 / (1 + Math.Pow(10, (avgB - avgA) / 400.0));
    }

    private static double Cost(List<RotationMatch> matches, Dictionary<string, int> partnerHistory,
        Dictionary<string, int> opponentHistory, bool balance)
    {
        var total = 0.0;
        foreach (var m in matches)
        {
            total += WeightPartner * Pairs(m.TeamA.Select(x => x.UserId).ToList())
                .Sum(k => partnerHistory.GetValueOrDefault(k, 0));
            total += WeightPartner * Pairs(m.TeamB.Select(x => x.UserId).ToList())
                .Sum(k => partnerHistory.GetValueOrDefault(k, 0));
            total += m.TeamA.Sum(a => m.TeamB.Sum(b =>
                WeightOpponent * opponentHistory.GetValueOrDefault(PairKey(a.UserId, b.UserId), 0)));
            if (balance) total += WeightImbalance * Math.Abs(m.ExpectedA - 0.5);
        }
        return total;
    }

    private static IEnumerable<string> Pairs(List<long> team)
    {
        for (var i = 0; i < team.Count; i++)
        for (var j = i + 1; j < team.Count; j++)
            yield return PairKey(team[i], team[j]);
    }

    private static void RecordPairs(Dictionary<string, int> history, List<long> team)
    {
        foreach (var key in Pairs(team)) Bump(history, key);
    }

    private static void Bump(Dictionary<string, int> map, string key) =>
        map[key] = map.GetValueOrDefault(key, 0) + 1;

    private static string PairKey(long a, long b) => a < b ? $"{a}_{b}" : $"{b}_{a}";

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
