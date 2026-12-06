using Microsoft.EntityFrameworkCore;

namespace ShukeyuNet.Api.Services;

/// <summary>每 5 分钟把结束时间已过的球局置为已结束，对齐 Java GameCleanupService。</summary>
public sealed class GameCleanupHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<GameCleanupHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var now = DateTime.Now;
        var next = now.Date.AddMinutes((int)Math.Ceiling(now.TimeOfDay.TotalMinutes / 5) * 5);
        var delay = next - now;
        if (delay < TimeSpan.Zero) delay = TimeSpan.FromMinutes(5);
        try
        {
            await Task.Delay(delay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "过期球局清理失败");
            }
            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var games = await db.Games.Where(x => x.Status == 0 || x.Status == 1)
            .ToListAsync(cancellationToken);
        var expired = games.Where(x => IsExpired(x, today, now)).ToList();
        if (expired.Count == 0) return;

        foreach (var game in expired)
        {
            game.Status = 2;
            game.UpdateTime = now;
        }
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("过期球局自动结束 {Count} 场", expired.Count);
    }

    private static bool IsExpired(Data.GameEntity game, DateOnly today, DateTime now)
    {
        if (!game.PlayDate.HasValue) return false;
        var date = game.PlayDate.Value;
        if (game.EndTime.HasValue)
            return date.ToDateTime(TimeOnly.FromTimeSpan(game.EndTime.Value)) < now;
        if (game.StartTime.HasValue)
            return date.ToDateTime(TimeOnly.FromTimeSpan(game.StartTime.Value)).AddHours(3) < now;
        return date < today && date.AddDays(3) < today;
    }
}
