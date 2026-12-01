using System.Numerics;
using ShukeyuNet.Api.Common;

namespace ShukeyuNet.Api.Services;

/// <summary>赛事引擎：分组、循环赛、排名、淘汰签表与场次统计，复刻 Java TournamentEngine。</summary>
public sealed class TournamentEngineService
{
    public sealed record Pair(long? A, long? B);
    public sealed record Standing(long EntryId, int Win, int Loss, int PointDiff);
    public sealed record Ranked(long EntryId, int Rank);

    public int GroupCount(int total, int groupSize)
    {
        if (groupSize < 2) throw new BizException(ErrorCodes.ParamError, "每组至少 2 队");
        return total < 2 ? 0 : (total + groupSize - 1) / groupSize;
    }

    public List<List<long>> DrawGroups(List<long> entryIds, int groupSize)
    {
        var pool = Shuffle(entryIds.ToList());
        var count = GroupCount(pool.Count, groupSize);
        if (count == 0) return [];

        var baseSize = pool.Count / count;
        var extra = pool.Count % count;
        var groups = new List<List<long>>();
        var cursor = 0;
        for (var i = 0; i < count; i++)
        {
            var size = baseSize + (i < extra ? 1 : 0);
            groups.Add(pool.Skip(cursor).Take(size).ToList());
            cursor += size;
        }
        return groups;
    }

    public List<List<Pair>> RoundRobin(List<long> entryIds, int requestedRounds)
    {
        var baseRounds = FullRoundRobin(entryIds);
        if (baseRounds.Count == 0) return [];
        if (requestedRounds <= 0) return baseRounds;
        if (requestedRounds <= baseRounds.Count) return baseRounds.Take(requestedRounds).ToList();

        var result = new List<List<Pair>>();
        for (var i = 0; i < requestedRounds; i++)
        {
            var source = baseRounds[i % baseRounds.Count];
            var swap = i / baseRounds.Count % 2 == 1;
            result.Add(swap ? source.Select(x => new Pair(x.B, x.A)).ToList() : source);
        }
        return result;
    }

    public List<Ranked> RankGroup(List<Standing> standings)
    {
        var ordered = standings
            .OrderByDescending(x => x.Win)
            .ThenByDescending(x => x.PointDiff)
            .ThenBy(x => x.EntryId)
            .ToList();
        var result = new List<Ranked>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var rank = i == 0 ? 1 :
                ordered[i].Win == ordered[i - 1].Win && ordered[i].PointDiff == ordered[i - 1].PointDiff
                    ? result[i - 1].Rank
                    : i + 1;
            result.Add(new Ranked(ordered[i].EntryId, rank));
        }
        return result;
    }

    public int KnockoutSize(int advanceCount)
    {
        if (advanceCount < 4 || advanceCount > 256)
            throw new BizException(ErrorCodes.ParamError, "淘汰赛规模需在 4-256 之间");
        var size = HighestOneBit(advanceCount);
        if (size != advanceCount) throw new BizException(ErrorCodes.ParamError, "晋级队伍需为 2 的幂规模");
        return size;
    }

    public int KnockoutBracketSize(int advanceCount, int requestedRounds)
    {
        if (advanceCount < 2) return 0;
        var fit = HighestOneBit(advanceCount);
        if (fit != advanceCount) fit <<= 1;
        if (requestedRounds >= 1)
        {
            var rounds = Math.Min(requestedRounds, 7);
            var want = 1 << (rounds + 1);
            if (want > fit) fit = want;
        }
        return Math.Min(fit, 256);
    }

    public List<Pair> SeedPairs(List<long> ranked, int size)
    {
        if (size < 2 || ranked.Count == 0) return [];
        var positions = new long?[size];
        var half = size / 2;
        var leftCount = Math.Min((ranked.Count + 1) / 2, half);
        for (var i = 0; i < ranked.Count; i++)
        {
            if (i < leftCount) positions[i] = ranked[i];
            else
            {
                var idx = half + (i - leftCount);
                if (idx < size) positions[idx] = ranked[i];
            }
        }
        var result = new List<Pair>();
        for (var i = 0; i < half; i++) result.Add(new Pair(positions[i], positions[size - 1 - i]));
        return result;
    }

    public List<Pair> ShufflePairs(List<long> winners)
    {
        if (winners.Count < 2) return [];
        if (winners.Count % 2 != 0) throw new BizException(ErrorCodes.SystemError, "胜者数量必须为偶数");
        var pool = Shuffle(winners.ToList());
        var result = new List<Pair>();
        for (var i = 0; i < pool.Count; i += 2) result.Add(new Pair(pool[i], pool[i + 1]));
        return result;
    }

    public int GroupRounds(int teamCount) => teamCount < 2 ? 0 : teamCount % 2 == 0 ? teamCount - 1 : teamCount;

    public int GroupMatchesPerRound(int teamCount) => teamCount % 2 == 0 ? teamCount / 2 : (teamCount - 1) / 2;

    public int GroupTotalMatches(int teamCount, int requestedRounds)
    {
        if (teamCount < 2) return 0;
        var rounds = requestedRounds <= 0 ? GroupRounds(teamCount) : requestedRounds;
        return rounds * GroupMatchesPerRound(teamCount);
    }

    public int KnockoutRounds(int size) => size < 4 ? 0 : BitOperations.TrailingZeroCount(size) - 1;

    public int KnockoutMatches(int size) => size < 4 ? 0 : size - 2;

    public string GroupNo(int seq)
    {
        if (seq < 1) throw new BizException(ErrorCodes.ParamError, "组序号无效");
        var chars = new List<char>();
        var n = seq;
        while (n > 0)
        {
            var rem = (n - 1) % 26;
            chars.Insert(0, (char)('A' + rem));
            n = (n - 1) / 26;
        }
        return new string([.. chars]);
    }

    public List<T> Shuffle<T>(List<T> list)
    {
        var result = list.ToList();
        for (var i = result.Count - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (result[i], result[j]) = (result[j], result[i]);
        }
        return result;
    }

    private static List<List<Pair>> FullRoundRobin(List<long> entryIds)
    {
        if (entryIds.Count < 2) return [];
        var rot = entryIds.ToList();
        if (rot.Count % 2 != 0) rot.Add(0);
        var rounds = new List<List<Pair>>();
        for (var r = 0; r < rot.Count - 1; r++)
        {
            var pairs = new List<Pair>();
            for (var i = 0; i < rot.Count / 2; i++)
            {
                var a = rot[i];
                var b = rot[rot.Count - 1 - i];
                if (a != 0 && b != 0) pairs.Add(new Pair(a, b));
            }
            rounds.Add(pairs);
            var last = rot[^1];
            rot.RemoveAt(rot.Count - 1);
            rot.Insert(1, last);
        }
        return rounds;
    }

    private static int HighestOneBit(int value)
    {
        if (value <= 0) return 0;
        return 1 << BitOperations.Log2((uint)value);
    }
}
