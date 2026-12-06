using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Data;

namespace ShukeyuNet.Api.Services;

/// <summary>AI 数据工具：把「我的积分 / 我的球局 / 即将开始的球局」转成可引用的事实文本。</summary>
public sealed class AiDataToolService(AppDbContext db)
{
    public sealed record ToolRunResult(List<string> Names, List<string> Facts);

    public async Task<ToolRunResult> ExecuteAsync(long userId, string message)
    {
        var names = new List<string>();
        var facts = new List<string>();
        var wantsRating = message.Contains("我") && (message.Contains("积分") || message.Contains("分") || message.Contains("战绩"));
        var wantsMine = message.Contains("我") && (message.Contains("球局") || message.Contains("报名"));
        var wantsUpcoming = message.Contains("最近") || message.Contains("即将") || message.Contains("有什么球局");

        if (wantsMine)
        {
            names.Add("MY_GAMES");
            facts.Add(await MyGamesAsync(userId));
        }
        else if (wantsRating)
        {
            names.Add("MY_RATING");
            facts.Add(await MyRatingAsync(userId));
        }
        if (wantsUpcoming && names.Count < 2)
        {
            names.Add("UPCOMING_GAMES");
            facts.Add(await UpcomingGamesAsync());
        }
        return new ToolRunResult(names.Take(2).ToList(), facts.Take(2).ToList());
    }

    private async Task<string> MyRatingAsync(long userId)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == userId);
        if (user is null) return "未查询到你的账号信息。";
        var rank = await db.Users.CountAsync(x => x.Rating > user.Rating) + 1;
        var winRate = user.GamesPlayed == 0 ? 0 : Math.Round(user.WinCount * 100.0 / user.GamesPlayed, 1);
        return $"我的积分：综合 {user.Rating}，单打 {user.RatingSingles}，男/女双 {user.RatingDoubles}，混双 {user.RatingMixed}；" +
               $"战绩 {user.WinCount} 胜 {user.LossCount} 负（胜率 {winRate}%），当前排名约第 {rank} 名。";
    }

    private async Task<string> MyGamesAsync(long userId)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var ids = await db.Registrations.Where(x => x.UserId == userId).Select(x => x.GameId).ToListAsync();
        var mine = await db.Games.Where(x => ids.Contains(x.Id) && x.Status <= 1 && x.PlayDate >= today)
            .OrderBy(x => x.PlayDate).ThenBy(x => x.StartTime).Take(5).ToListAsync();
        var upcoming = mine.Count == 0
            ? "暂无即将开始的报名球局。"
            : string.Join("；", mine.Select(x => $"{x.PlayDate:yyyy-MM-dd} {x.Title}（{x.Location}）"));
        var created = await db.Games.CountAsync(x => x.CreatorId == userId && x.Status == 0 && x.PlayDate >= today);
        return $"我即将参加的球局：{upcoming}。我发起且仍在报名的球局 {created} 场。";
    }

    private async Task<string> UpcomingGamesAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var games = await db.Games.Where(x => x.Status == 0 && !x.Hidden && x.PlayDate >= today)
            .OrderBy(x => x.PlayDate).ThenBy(x => x.StartTime).Take(5).ToListAsync();
        if (games.Count == 0) return "近期没有开放报名的球局。";
        var parts = new List<string>();
        foreach (var game in games)
        {
            var count = await db.Registrations.CountAsync(x => x.GameId == game.Id);
            parts.Add($"{game.PlayDate:yyyy-MM-dd} {game.Title}（{game.Location}，{count}/{game.MaxPlayers} 人）");
        }
        return "近期球局：" + string.Join("；", parts) + "。";
    }
}
