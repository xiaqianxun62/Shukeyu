namespace ShukeyuNet.Api.Services;

/// <summary>每 10 分钟全量校准 Redis 积分榜，与 Java @Scheduled 对齐。</summary>
public sealed class RankingSyncHostedService(IServiceProvider services, ILogger<RankingSyncHostedService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = services.CreateScope();
                var ranking = scope.ServiceProvider.GetRequiredService<RankingService>();
                await ranking.RebuildAsync();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "积分榜定时校准失败");
            }
            await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken);
        }
    }
}
