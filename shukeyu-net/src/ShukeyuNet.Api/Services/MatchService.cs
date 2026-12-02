using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>对局上报、现场计分与 ELO 结算写回，结算口径与 Java EloCalculator/MatchSettleService 对齐。</summary>
public sealed class MatchService(AppDbContext db, RankingService ranking)
{
    private const int GenderMale = 1;
    private const int GenderFemale = 2;
    private const double MaleVsFemaleEdge = 100;
    private const double FemaleVsMaleEdge = 100;
    private const int MarginWinScore = 21;
    private const double MarginFloor = 0.25;
    private const double MarginBonusRate = 0.5;

    public async Task<object> ReportAsync(long userId, MatchReportRequest request)
    {
        if (request.TeamA.Count == 0 || request.TeamB.Count == 0)
            throw new BizException(ErrorCodes.ParamError, "对阵双方不能为空");
        var now = DateTime.Now;
        var match = new MatchGame
        {
            GameId = request.GameId,
            Format = request.Format,
            TeamA = string.Join(',', request.TeamA),
            TeamB = string.Join(',', request.TeamB),
            ScoreA = request.ScoreA,
            ScoreB = request.ScoreB,
            Winner = request.Winner,
            SettleStatus = 0,
            CreateTime = now,
        };
        db.Matches.Add(match);
        db.MatchScoreLogs.Add(new MatchScoreLog
        {
            MatchId = match.Id, GameId = request.GameId, OperatorId = userId, Action = 1,
            ScoreA = request.ScoreA, ScoreB = request.ScoreB, CreateTime = now,
        });
        await db.SaveChangesAsync();
        await SettleAsync(match);
        return new { matchId = match.Id, winner = match.Winner, settled = match.SettleStatus > 0 };
    }

    public async Task<object> ScoreAsync(long userId, long matchId, MatchScoreRequest request)
    {
        var match = await db.Matches.FirstOrDefaultAsync(x => x.Id == matchId)
                    ?? throw new BizException(ErrorCodes.NotFound, "对阵不存在");
        if (request.ScoreA < 0 || request.ScoreB < 0)
            throw new BizException(ErrorCodes.ParamError, "比分不能为负");

        var prevA = match.ScoreA;
        var prevB = match.ScoreB;
        db.MatchScoreLogs.Add(new MatchScoreLog
        {
            MatchId = matchId, GameId = match.GameId, OperatorId = userId,
            Action = match.Winner == 0 ? 1 : 2,
            ScoreA = request.ScoreA, ScoreB = request.ScoreB,
            PrevScoreA = prevA, PrevScoreB = prevB, CreateTime = DateTime.Now,
        });
        match.RefereeId = userId;

        if (request.ScoreA == 0 && request.ScoreB == 0 && match.SettleStatus > 0)
        {
            await RollbackAsync(match);
            match.ScoreA = 0;
            match.ScoreB = 0;
            match.Winner = 0;
        }
        else
        {
            match.ScoreA = request.ScoreA;
            match.ScoreB = request.ScoreB;
            match.Winner = request.ScoreA > request.ScoreB ? 1 : request.ScoreB > request.ScoreA ? 2 : 0;
            if (match.Winner != 0) await SettleAsync(match);
        }
        match.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return new { matchId, winner = match.Winner, scoreA = match.ScoreA, scoreB = match.ScoreB, settled = match.SettleStatus > 0 };
    }

    public async Task<object> MyMatchesAsync(long userId)
    {
        var rows = await db.Matches.OrderByDescending(x => x.CreateTime).ToListAsync();
        var mine = rows.Where(x => ParseIds(x.TeamA).Contains(userId) || ParseIds(x.TeamB).Contains(userId)).ToList();
        var ids = mine.SelectMany(x => ParseIds(x.TeamA).Concat(ParseIds(x.TeamB))).Distinct().ToList();
        var users = await db.Users.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x);
        var games = await db.Games.ToDictionaryAsync(x => x.Id, x => x.Title);
        return mine.Select(x =>
        {
            var teamA = ParseIds(x.TeamA);
            var teamB = ParseIds(x.TeamB);
            var inA = teamA.Contains(userId);
            var myWin = x.Winner == 0 ? false : (x.Winner == 1) == inA;
            return new
            {
                matchId = x.Id,
                gameId = x.GameId,
                gameTitle = games.GetValueOrDefault(x.GameId, ""),
                format = x.Format,
                scoreA = x.ScoreA,
                scoreB = x.ScoreB,
                winner = x.Winner,
                myWin,
                teamA = teamA.Select(id => new { userId = id, name = users.GetValueOrDefault(id)?.Name ?? "球友" }).ToList(),
                teamB = teamB.Select(id => new { userId = id, name = users.GetValueOrDefault(id)?.Name ?? "球友" }).ToList(),
                createTime = x.CreateTime,
            };
        }).ToList();
    }

    public async Task<object> MyRatingHistoryAsync(long userId)
    {
        var rows = await db.RatingHistories.Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreateTime).ToListAsync();
        return rows.Select(x => new
        {
            id = x.Id,
            matchId = x.MatchId,
            ratingBefore = x.RatingBefore,
            ratingAfter = x.RatingAfter,
            delta = x.Delta,
            kFactor = x.KFactor,
            expected = x.Expected,
            category = x.Category,
            marginDelta = x.MarginDelta,
            genderAdjust = x.GenderAdjust,
            createTime = x.CreateTime,
        }).ToList();
    }

    private sealed record PlayerInput(long Id, int Rating, int Played, int Gender);

    private async Task SettleAsync(MatchGame match)
    {
        if (match.SettleStatus > 0 || match.Winner == 0) return;
        var idsA = ParseIds(match.TeamA);
        var idsB = ParseIds(match.TeamB);
        var ids = idsA.Concat(idsB).Distinct().ToList();
        var users = await db.Users.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x);
        if (ids.Any(id => !users.ContainsKey(id))) return;

        var category = Category(match.Format);
        var teamA = idsA.Select(id => new PlayerInput(id, Rating(users[id], category), CategoryPlayed(users[id], category), users[id].Gender)).ToList();
        var teamB = idsB.Select(id => new PlayerInput(id, Rating(users[id], category), CategoryPlayed(users[id], category), users[id].Gender)).ToList();

        var handicapA = GenderHandicap(teamA, teamB);
        var handicapB = GenderHandicap(teamB, teamA);
        var gap = teamB.Average(x => x.Rating) - teamA.Average(x => x.Rating) + handicapA - handicapB;
        var expectedA = 1 / (1 + Math.Pow(10, gap / 400.0));
        var expectedB = 1 - expectedA;

        var baseK = (int)Math.Round(teamA.Concat(teamB).Average(x => K(x.Played)));
        var winScore = match.Winner == 1 ? match.ScoreA : match.ScoreB;
        var loseScore = match.Winner == 1 ? match.ScoreB : match.ScoreA;
        var bonus = MarginBonus(winScore, loseScore, baseK);
        var now = DateTime.Now;

        foreach (var player in teamA)
            await ApplyAsync(users[player.Id], category, expectedA, match.Winner == 1,
                bonus, handicapA, match.Id, now);
        foreach (var player in teamB)
            await ApplyAsync(users[player.Id], category, expectedB, match.Winner == 2,
                bonus, handicapB, match.Id, now);

        foreach (var user in users.Values)
            user.Rating = (user.RatingSingles + user.RatingDoubles + user.RatingMixed) / 3;
        match.SettleStatus = 1;
        match.SettleTime = now;
        await db.SaveChangesAsync();
    }

    private async Task ApplyAsync(UserEntity user, int category, double expected, bool won,
        int marginBonus, double genderAdjust, long matchId, DateTime now)
    {
        var before = Rating(user, category);
        var k = K(CategoryPlayed(user, category));
        var margin = won ? marginBonus : -marginBonus;
        var delta = (int)Math.Round(k * ((won ? 1.0 : 0.0) - expected)) + margin;
        SetRating(user, category, before + delta);
        if (won) AddWin(user, category); else AddLoss(user, category);
        user.GamesPlayed++;
        if (won) user.WinCount++; else user.LossCount++;
        user.Rating = (user.RatingSingles + user.RatingDoubles + user.RatingMixed) / 3;
        db.RatingHistories.Add(new RatingHistory
        {
            UserId = user.Id, MatchId = matchId, RatingBefore = before, RatingAfter = before + delta,
            Delta = delta, KFactor = k, Expected = Math.Round((decimal)expected, 4), Category = category,
            MarginDelta = margin, GenderAdjust = Math.Round((decimal)genderAdjust, 2),
            CreateTime = now,
        });
        await ranking.UpdateScoreAsync(user.Id, Rating(user, category), category);
        await Task.CompletedTask;
    }

    private async Task RollbackAsync(MatchGame match)
    {
        var rows = await db.RatingHistories.Where(x => x.MatchId == match.Id)
            .OrderBy(x => x.Id).ToListAsync();
        if (rows.Count == 0) return;

        var idsA = ParseIds(match.TeamA);
        var idsB = ParseIds(match.TeamB);
        var users = await db.Users.Where(x => rows.Select(r => r.UserId).Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        foreach (var row in rows)
        {
            if (!users.TryGetValue(row.UserId, out var user)) continue;
            var inA = idsA.Contains(row.UserId);
            var inB = idsB.Contains(row.UserId);
            var won = (inA && match.Winner == 1) || (inB && match.Winner == 2);
            var category = row.Category == 0 ? 1 : row.Category;
            SetRating(user, category, row.RatingBefore);
            if (won) SubWin(user, category); else SubLoss(user, category);
            user.GamesPlayed = Math.Max(0, user.GamesPlayed - 1);
            if (won) user.WinCount = Math.Max(0, user.WinCount - 1);
            else user.LossCount = Math.Max(0, user.LossCount - 1);
            user.Rating = (user.RatingSingles + user.RatingDoubles + user.RatingMixed) / 3;
            await ranking.UpdateScoreAsync(user.Id, Rating(user, category), category);
            db.RatingHistories.Remove(row);
        }
        match.SettleStatus = 0;
        match.SettleTime = null;
    }

    private static double GenderHandicap(List<PlayerInput> own, List<PlayerInput> opponent)
    {
        if (own.Count == 0 || opponent.Count == 0) return 0;
        var oppMales = opponent.Count(x => x.Gender == GenderMale);
        var oppFemales = opponent.Count(x => x.Gender == GenderFemale);
        if (oppMales + oppFemales == 0) return 0;
        var maleShare = (double)oppMales / opponent.Count;
        var femaleShare = (double)oppFemales / opponent.Count;
        var sum = own.Sum(p => p.Gender switch
        {
            GenderMale => -MaleVsFemaleEdge * femaleShare,
            GenderFemale => FemaleVsMaleEdge * maleShare,
            _ => 0,
        });
        return sum / own.Count;
    }

    private static int MarginBonus(int scoreWin, int scoreLose, int baseK)
    {
        if (baseK <= 0) return 0;
        var margin = Math.Abs(scoreWin - scoreLose);
        if (margin <= 0) return 0;
        var ratio = Math.Min(1.0, (double)margin / MarginWinScore);
        var span = Math.Max(1e-6, 1.0 - Math.Min(MarginFloor, 0.99));
        var factor = Math.Max(0.0, (ratio - MarginFloor) / span);
        return factor <= 0 ? 0 : (int)Math.Round(baseK * MarginBonusRate * factor);
    }

    private static int Category(int format) => format switch
    {
        1 => 1,
        4 => 3,
        _ => 2,
    };

    private static int Rating(UserEntity user, int category) => category switch
    {
        1 => user.RatingSingles,
        3 => user.RatingMixed,
        _ => user.RatingDoubles,
    };

    private static int CategoryPlayed(UserEntity user, int category) => category switch
    {
        1 => user.SinglesPlayed,
        3 => user.MixedPlayed,
        _ => user.DoublesPlayed,
    };

    private static void SetRating(UserEntity user, int category, int value)
    {
        switch (category)
        {
            case 1: user.RatingSingles = value; break;
            case 3: user.RatingMixed = value; break;
            default: user.RatingDoubles = value; break;
        }
    }

    private static void AddWin(UserEntity user, int category)
    {
        switch (category)
        {
            case 1: user.SinglesWin++; user.SinglesPlayed++; break;
            case 3: user.MixedWin++; user.MixedPlayed++; break;
            default: user.DoublesWin++; user.DoublesPlayed++; break;
        }
    }

    private static void AddLoss(UserEntity user, int category)
    {
        switch (category)
        {
            case 1: user.SinglesLoss++; user.SinglesPlayed++; break;
            case 3: user.MixedLoss++; user.MixedPlayed++; break;
            default: user.DoublesLoss++; user.DoublesPlayed++; break;
        }
    }

    private static void SubWin(UserEntity user, int category)
    {
        switch (category)
        {
            case 1: user.SinglesWin = Math.Max(0, user.SinglesWin - 1); user.SinglesPlayed = Math.Max(0, user.SinglesPlayed - 1); break;
            case 3: user.MixedWin = Math.Max(0, user.MixedWin - 1); user.MixedPlayed = Math.Max(0, user.MixedPlayed - 1); break;
            default: user.DoublesWin = Math.Max(0, user.DoublesWin - 1); user.DoublesPlayed = Math.Max(0, user.DoublesPlayed - 1); break;
        }
    }

    private static void SubLoss(UserEntity user, int category)
    {
        switch (category)
        {
            case 1: user.SinglesLoss = Math.Max(0, user.SinglesLoss - 1); user.SinglesPlayed = Math.Max(0, user.SinglesPlayed - 1); break;
            case 3: user.MixedLoss = Math.Max(0, user.MixedLoss - 1); user.MixedPlayed = Math.Max(0, user.MixedPlayed - 1); break;
            default: user.DoublesLoss = Math.Max(0, user.DoublesLoss - 1); user.DoublesPlayed = Math.Max(0, user.DoublesPlayed - 1); break;
        }
    }

    private static int K(int gamesPlayed) => gamesPlayed <= 20 ? 40 : gamesPlayed <= 60 ? 24 : 16;

    private static List<long> ParseIds(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => long.TryParse(x.Trim(), out var id) ? id : 0)
                .Where(x => x > 0).ToList();
}
