using ShukeyuNet.Api.Common;

namespace ShukeyuNet.Api.Services;

/// <summary>球局自动编排引擎：方案 1-8 + 单轮/循环赛，口径对齐 Java ArrangeEngine。</summary>
public sealed class ArrangeEngineService
{
    public sealed record Player(long Id, int Gender, int Rating);
    public sealed record Match(int Format, List<long> TeamA, List<long> TeamB);
    public sealed record Result(int SchemeId, string SchemeName, bool RoundRobin, List<Match> Matches);

    private static readonly string[] SchemeNames =
        ["自动", "全单打", "全混双", "全男双", "全女双", "混搭·混双优先", "混搭·同性别优先", "混双·纯随机", "全随机"];

    public Result Arrange(List<Player> players, int? schemeId, bool roundRobin)
    {
        if (players.Count < 4) throw new BizException(ErrorCodes.ParamError, "报名人数不足，至少需要 4 人");

        var scheme = schemeId is >= 1 and <= 8 ? schemeId.Value : AutoScheme(players);
        var males = players.Where(x => x.Gender == 1).OrderByDescending(x => x.Rating).ThenBy(x => x.Id).ToList();
        var females = players.Where(x => x.Gender == 2).OrderByDescending(x => x.Rating).ThenBy(x => x.Id).ToList();
        var sorted = players.OrderByDescending(x => x.Rating).ThenBy(x => x.Id).ToList();

        List<List<Player>> teams;
        List<Match> matches;
        switch (scheme)
        {
            case 1:
                teams = sorted.Select(x => new List<Player> { x }).ToList();
                matches = Build(teams, roundRobin, 1);
                break;
            case 2:
                teams = males.Zip(females, (m, f) => new List<Player> { m, f }).ToList();
                matches = Build(teams, roundRobin, 4);
                break;
            case 3:
            case 4:
            {
                var same = scheme == 3 ? males : females;
                if (same.Count < 4) throw new BizException(ErrorCodes.ParamError, "该赛制至少需要 4 名同性球友");
                teams = SnakePairs(same);
                matches = Build(teams, roundRobin, scheme == 3 ? 2 : 3);
                break;
            }
            case 5:
            {
                teams = MixedPreferred(males, females);
                matches = Build(teams, roundRobin, null);
                break;
            }
            case 6:
            {
                teams = new List<List<Player>>();
                if (males.Count >= 4) teams.AddRange(SnakePairs(males));
                if (females.Count >= 4) teams.AddRange(SnakePairs(females));
                matches = Build(teams, roundRobin, null);
                break;
            }
            case 7:
            {
                var shuffledMales = Shuffle(males);
                var shuffledFemales = Shuffle(females);
                teams = shuffledMales.Zip(shuffledFemales, (m, f) => new List<Player> { m, f }).ToList();
                matches = Build(teams, roundRobin, 4);
                break;
            }
            default:
            {
                var all = Shuffle(sorted);
                teams = new List<List<Player>>();
                for (var i = 0; i + 1 < all.Count; i += 2) teams.Add([all[i], all[i + 1]]);
                matches = Build(teams, roundRobin, 5);
                break;
            }
        }

        matches = Dedup(matches);
        if (matches.Count == 0) throw new BizException(ErrorCodes.ParamError, "当前报名构成无法生成有效对阵");
        return new Result(scheme, SchemeNames[scheme], roundRobin, matches);
    }

    private static int AutoScheme(List<Player> players)
    {
        var male = players.Count(x => x.Gender == 1);
        var female = players.Count(x => x.Gender == 2);
        if (male == female) return 2;
        if (female <= 1) return 3;
        if (male <= 1) return 4;
        return male > female ? 5 : 6;
    }

    private static List<List<Player>> SnakePairs(List<Player> players)
    {
        var teams = new List<List<Player>>();
        for (var i = 0; i < players.Count / 2; i++)
        {
            teams.Add([players[i], players[players.Count - 1 - i]]);
        }
        return teams;
    }

    private static List<List<Player>> MixedPreferred(List<Player> males, List<Player> females)
    {
        var teams = new List<List<Player>>();
        var mixedCount = Math.Min(males.Count, females.Count);
        for (var i = 0; i < mixedCount; i++) teams.Add([males[i], females[i]]);

        var extraMales = males.Skip(mixedCount).ToList();
        var extraFemales = females.Skip(mixedCount).ToList();
        if (extraMales.Count >= 2) teams.Add(extraMales.Take(2).ToList());
        if (extraFemales.Count >= 2) teams.Add(extraFemales.Take(2).ToList());
        return teams;
    }

    private static List<Match> Build(List<List<Player>> teams, bool roundRobin, int? fixedFormat)
    {
        var pairs = new List<(List<Player> A, List<Player> B)>();
        if (roundRobin)
        {
            for (var i = 0; i < teams.Count; i++)
            {
                for (var j = i + 1; j < teams.Count; j++) pairs.Add((teams[i], teams[j]));
            }
        }
        else
        {
            for (var i = 0; i < teams.Count / 2; i++)
            {
                pairs.Add((teams[i], teams[teams.Count - 1 - i]));
            }
        }

        return pairs.Select(pair => new Match(
            fixedFormat ?? FormatOf(pair.A),
            pair.A.Select(x => x.Id).ToList(),
            pair.B.Select(x => x.Id).ToList())).ToList();
    }

    private static int FormatOf(List<Player> team)
    {
        if (team.Count <= 1) return 1;
        var genders = team.Select(x => x.Gender).Distinct().ToList();
        if (genders.Count > 1) return 4;
        return genders[0] == 1 ? 2 : 3;
    }

    private static List<Match> Dedup(List<Match> matches)
    {
        var seen = new HashSet<string>();
        var result = new List<Match>();
        foreach (var match in matches)
        {
            var a = string.Join(',', match.TeamA.OrderBy(x => x));
            var b = string.Join(',', match.TeamB.OrderBy(x => x));
            if (a == b) continue;
            var key = string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
            if (!seen.Add(key)) continue;
            result.Add(match);
        }
        return result;
    }

    private static List<Player> Shuffle(List<Player> players) =>
        players.OrderBy(_ => Random.Shared.Next()).ToList();
}
