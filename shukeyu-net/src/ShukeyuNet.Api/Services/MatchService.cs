using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>对局上报、现场计分与 ELO 结算写回（先落 DB，Redis 榜单后续可补）。</summary>
public sealed class MatchService(AppDbContext db, RankingService ranking)
{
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
            .OrderByDescending(x => x.CreateTime).Take(100).ToListAsync();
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
            createTime = x.CreateTime,
        }).ToList();
    }

    private async Task SettleAsync(MatchGame match)
    {
        if (match.SettleStatus > 0 || match.Winner == 0) return;
        var ids = ParseIds(match.TeamA).Concat(ParseIds(match.TeamB)).Distinct().ToList();
        var users = await db.Users.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x);
        if (ids.Any(id => !users.ContainsKey(id))) return;

        var category = Category(match.Format);
        var avgA = ParseIds(match.TeamA).Average(id => Rating(users[id], category));
        var avgB = ParseIds(match.TeamB).Average(id => Rating(users[id], category));
        var expectedA = 1 / (1 + Math.Pow(10, (avgB - avgA) / 400.0));
        var scoreA = match.Winner == 1 ? 1.0 : 0.0;
        var now = DateTime.Now;

        foreach (var id in ParseIds(match.TeamA))
        {
            await ApplyAsync(users[id], category, scoreA, expectedA, match.Id, now);
            await ranking.UpdateScoreAsync(id, category, Rating(users[id], category));
        }
        foreach (var id in ParseIds(match.TeamB))
        {
            await ApplyAsync(users[id], category, 1 - scoreA, 1 - expectedA, match.Id, now);
            await ranking.UpdateScoreAsync(id, category, Rating(users[id], category));
        }
        match.SettleStatus = 1;
        match.SettleTime = now;
        await db.SaveChangesAsync();
    }

    private async Task ApplyAsync(UserEntity user, int category, double score, double expected, long matchId, DateTime now)
    {
        var before = Rating(user, category);
        var k = K(user.GamesPlayed);
        var delta = (int)Math.Round(k * (score - expected));
        SetRating(user, category, before + delta);
        if (score > 0.5) AddWin(user, category); else AddLoss(user, category);
        user.GamesPlayed++;
        user.Rating = (user.RatingSingles + user.RatingDoubles + user.RatingMixed) / 3;
        db.RatingHistories.Add(new RatingHistory
        {
            UserId = user.Id, MatchId = matchId, RatingBefore = before, RatingAfter = before + delta,
            Delta = delta, KFactor = k, Expected = (decimal)expected, Category = category,
            CreateTime = now,
        });
        await Task.CompletedTask;
    }

    private async Task RollbackAsync(MatchGame match)
    {
        var rows = await db.RatingHistories.Where(x => x.MatchId == match.Id).ToListAsync();
        foreach (var row in rows)
        {
            var user = await db.Users.FirstOrDefaultAsync(x => x.Id == row.UserId);
            if (user is null) continue;
            SetRating(user, row.Category, row.RatingBefore);
            if (row.Delta > 0) SubWin(user, row.Category); else if (row.Delta < 0) SubLoss(user, row.Category);
            user.GamesPlayed = Math.Max(0, user.GamesPlayed - 1);
            await ranking.UpdateScoreAsync(user.Id, row.Category, Rating(user, row.Category));
            db.RatingHistories.Remove(row);
        }
        if (rows.Count > 0)
        {
            var first = await db.Users.FirstOrDefaultAsync(x => x.Id == rows[0].UserId);
            if (first is not null) first.Rating = (first.RatingSingles + first.RatingDoubles + first.RatingMixed) / 3;
        }
        match.SettleStatus = 0;
        match.SettleTime = null;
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
