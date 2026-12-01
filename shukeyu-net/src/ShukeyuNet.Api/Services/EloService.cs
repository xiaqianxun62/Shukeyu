using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>ELO 规则说明与只读试算，计算口径对齐 Java EloCalculator 的主要参数。</summary>
public sealed class EloService
{
    private const int DefaultRating = 1200;
    private const int Gap = 200;
    private static readonly string[] SchemeNames =
        ["自动", "全单打", "全混双", "全男双", "全女双", "混搭·混双优先", "混搭·同性别优先", "混双·纯随机", "全随机"];

    public EloRulesDto Rules()
    {
        return new EloRulesDto(
            DefaultRating,
            "ELO 浮动制：赢强的多加分、赢弱的少加分、输给弱的扣分多",
            "E = 1 / (1 + 10^(有效分差 / 400))，Δ = K × (S − E) + 分差加成",
            new List<EloKRuleDto>
            {
                KRule("≤ 20 场", 10),
                KRule("21 – 60 场", 40),
                KRule("> 60 场", 80),
            },
            new List<EloScenarioDto>
            {
                Singles("势均力敌", DefaultRating, DefaultRating, "五五开，胜负波动最大"),
                Singles("强打弱", DefaultRating + Gap, DefaultRating, "强胜弱加分少，强负弱扣分多"),
                Singles("弱胜强", DefaultRating, DefaultRating + Gap, "爆冷奖励大"),
                Doubles("双打示例", DefaultRating + Gap, DefaultRating, DefaultRating, DefaultRating - Gap,
                    "A 队 (1400, 1200) vs B 队 (1200, 1000)"),
                CrossFormat("男双打女双", DefaultRating, false, "同分也会向男双倾斜，跨赛制取胜拿不到满额分"),
                CrossFormat("男双打混双", DefaultRating, true, "混双女生要顶男生的位置，期望被小幅压低"),
                MarginDoubles("苦战局", 21, 19, "净胜 2 分未达触发线，只有基础分没有分差加成"),
                MarginDoubles("碾压局", 21, 5, "净胜 16 分，胜方额外拿到接近上限的分差加成"),
            },
            new List<string>
            {
                "K 表为理论值保留一位小数，真实结算按四舍五入取整（如 9.6 → +10）",
                "初始积分 " + DefaultRating + " 分，历史场次按已结算对局数累计",
            },
            new List<string>
            {
                "同队两人使用同一个组合期望 E（按队伍平均分计算），但各自按自己的 K（各自历史场次）更新积分",
                "ELO 自带防刷：同一组合反复刷分，积分差拉开后强方几乎不得分",
            },
            new List<string>
            {
                "跨赛制不再只看积分：按队内每个人的性别折算「跨性别对抗成本」得到 handicap（正 = 吃亏，负 = 占便宜），折进有效分差",
                "男生场上对手有女生即占便宜，女生场上对手有男生即吃亏，各按对手异性占比线性折算，默认每人 100 分",
                "同赛制对局双方 handicap 完全抵消，期望仍是 0.5；未填写性别的球友按中性处理，不参与修正",
            },
            new List<string>
            {
                "局内分差动态调整：净胜分超过触发线（21 分制下约净胜 5 分）后开始加分，净胜分越多加成越高，21 分打满时胜方最多额外拿 K × 0.5 分",
                "加成严格零和——胜方加多少，负方就扣多少，不会凭空产生积分；未录入比分的对局不受影响",
            });
    }

    public EloSimulateDto Simulate(EloSimulateRequest request)
    {
        var maleCount = Math.Clamp(request.MaleCount, 0, 40);
        var femaleCount = Math.Clamp(request.FemaleCount, 0, 40);
        var players = new List<SimPlayer>();
        var ratingIndex = 0;

        for (var i = 1; i <= maleCount; i++)
        {
            players.Add(new SimPlayer(i, 1, $"男{i}", RatingAt(request.Ratings, ref ratingIndex), request.GamesPlayed));
        }
        for (var i = 1; i <= femaleCount; i++)
        {
            players.Add(new SimPlayer(maleCount + i, 2, $"女{i}", RatingAt(request.Ratings, ref ratingIndex), request.GamesPlayed));
        }

        var format = ResolveFormat(request);
        var schemeId = request.SchemeId ?? (format switch
        {
            2 => 3,
            3 => 4,
            4 => 2,
            _ => 1,
        });

        var matches = new List<EloSimMatchDto>();
        var groups = BuildGroups(players, format);
        for (var i = 0; i + 1 < groups.Count; i++)
        {
            var teamA = groups[i];
            var teamB = groups[i + 1];
            var winner = i < (request.Winners?.Count ?? 0) ? request.Winners![i] : 1;
            if (winner is not (1 or 2)) winner = 1;

            var expectedA = Expected(teamA.Average(x => x.Current), teamB.Average(x => x.Current));
            var expectedB = 1 - expectedA;
            var sideA = Settle(teamA, winner == 1 ? 1 : 0, expectedA);
            var sideB = Settle(teamB, winner == 2 ? 1 : 0, expectedB);

            matches.Add(new EloSimMatchDto(
                format, FormatName(format), winner,
                sideA, sideB, Round2(expectedA), Round2(expectedB)));
        }

        return new EloSimulateDto(
            schemeId,
            schemeId >= 1 && schemeId < SchemeNames.Length ? SchemeNames[schemeId] : "自动",
            players.Select(x => new EloSimPlayerDto(x.Id, x.Gender, x.Label, x.Rating, x.Current, x.GamesPlayed, K(x.GamesPlayed))).ToList(),
            matches);
    }

    private static EloKRuleDto KRule(string label, int sampleGames)
    {
        var k = K(sampleGames);
        var strong = DefaultRating + Gap;
        var weak = DefaultRating;
        var expectedStrong = Expected(strong, weak);
        return new EloKRuleDto(
            label, k,
            Round1(k * (1 - expectedStrong)),
            Round1(-k * expectedStrong),
            Round1(k * expectedStrong),
            Round1(-k * (1 - expectedStrong)));
    }

    private static EloScenarioDto Singles(string scene, int self, int rival, string note)
    {
        var expected = Expected(self, rival);
        return new EloScenarioDto(
            scene, self + " vs " + rival, Round2(expected),
            Delta(self, rival, 10, 1), Delta(self, rival, 10, 2), false, note);
    }

    private static EloScenarioDto Doubles(string scene, int a1, int a2, int b1, int b2, string note)
    {
        var expected = Expected((a1 + a2) / 2.0, (b1 + b2) / 2.0);
        return new EloScenarioDto(
            scene, "均值 " + (a1 + a2) / 2 + " vs " + (b1 + b2) / 2, Round2(expected),
            Delta((a1 + a2) / 2.0, (b1 + b2) / 2.0, 10, 1),
            Delta((a1 + a2) / 2.0, (b1 + b2) / 2.0, 10, 2), true, note);
    }

    private static EloScenarioDto CrossFormat(string scene, int rating, bool mixedOpponent, string note)
    {
        var handicap = mixedOpponent ? 50 : 100;
        var expected = 1 / (1 + Math.Pow(10, -handicap / 400.0));
        return new EloScenarioDto(
            scene, "男双 " + rating + " vs " + (mixedOpponent ? "混双 " : "女双 ") + rating, Round2(expected),
            (int)Math.Round(40 * (1 - expected)),
            (int)Math.Round(-40 * expected), true, note);
    }

    private static EloScenarioDto MarginDoubles(string scene, int scoreA, int scoreB, string note)
    {
        var expected = Expected(DefaultRating + Gap / 2.0, DefaultRating - Gap / 2.0);
        var margin = Math.Abs(scoreA - scoreB);
        var ratio = Math.Min(1.0, margin / 21.0);
        var factor = Math.Max(0.0, (ratio - 0.25) / 0.75);
        var bonus = (int)Math.Round(40 * 0.5 * factor);
        var win = (int)Math.Round(40 * (1 - expected)) + bonus;
        var loss = (int)Math.Round(-40 * expected) - bonus;
        return new EloScenarioDto(
            scene, "均值 " + (DefaultRating + Gap / 2) + " vs " + (DefaultRating - Gap / 2) + "，" + scoreA + ":" + scoreB,
            Round2(expected), win, loss, true, note);
    }

    private static List<EloSimSideDto> Settle(List<SimPlayer> team, double score, double expected)
    {
        var sides = new List<EloSimSideDto>();
        foreach (var player in team)
        {
            var delta = (int)Math.Round(K(player.GamesPlayed) * (score - expected));
            player.Current += delta;
            sides.Add(new EloSimSideDto(player.Id, player.Label, player.Current - delta, delta,
                player.Current, K(player.GamesPlayed), Round2(expected)));
        }
        return sides;
    }

    private static List<List<SimPlayer>> BuildGroups(List<SimPlayer> players, int format)
    {
        var groups = new List<List<SimPlayer>>();
        if (format == 1)
        {
            for (var i = 0; i + 1 < players.Count; i += 2) groups.Add([players[i], players[i + 1]]);
            return groups;
        }

        if (format == 4)
        {
            var males = players.Where(x => x.Gender == 1).ToList();
            var females = players.Where(x => x.Gender == 2).ToList();
            for (var i = 0; i < Math.Min(males.Count, females.Count); i++) groups.Add([males[i], females[i]]);
            return groups;
        }

        var gender = format == 2 ? 1 : 2;
        var same = players.Where(x => x.Gender == gender).ToList();
        for (var i = 0; i + 1 < same.Count; i += 2) groups.Add([same[i], same[i + 1]]);
        return groups;
    }

    private static int ResolveFormat(EloSimulateRequest request)
    {
        if (request.SchemeId is >= 1 and <= 8)
        {
            return request.SchemeId switch
            {
                1 or 5 or 6 or 8 => 1,
                2 or 7 => 4,
                3 => 2,
                4 => 3,
                _ => 1,
            };
        }
        if (request.Format is >= 1 and <= 4) return request.Format.Value;
        return request.Category switch
        {
            2 => 2,
            3 => 4,
            _ => 1,
        };
    }

    private static int RatingAt(List<int>? ratings, ref int index)
    {
        if (ratings is not null && index < ratings.Count) return ratings[index++];
        index++;
        return DefaultRating;
    }

    private static double Expected(double own, double opponent) =>
        1 / (1 + Math.Pow(10, (opponent - own) / 400.0));

    private static int Delta(double own, double opponent, int gamesPlayed, int winner) =>
        (int)Math.Round(K(gamesPlayed) * ((winner == 1 ? 1 : 0) - Expected(own, opponent)));

    private static int K(int gamesPlayed) => gamesPlayed <= 20 ? 40 : gamesPlayed <= 60 ? 24 : 16;

    private static double Round1(double value) => Math.Round(value * 10) / 10.0;

    private static double Round2(double value) => Math.Round(value * 100) / 100.0;

    private static string FormatName(int format) => format switch
    {
        2 => "男双",
        3 => "女双",
        4 => "混双",
        _ => "单打",
    };

    private sealed class SimPlayer(long id, int gender, string label, int rating, int gamesPlayed)
    {
        public long Id { get; } = id;
        public int Gender { get; } = gender;
        public string Label { get; } = label;
        public int Rating { get; } = rating;
        public int Current { get; set; } = rating;
        public int GamesPlayed { get; } = gamesPlayed;
    }
}
