using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Configuration;

namespace ShukeyuNet.Api.Services;

/// <summary>OpenAI 兼容流式网关：配额/并发/熔断守卫 + SSE delta 解析。</summary>
public sealed class AiGatewayService(
    IOptions<AppOptions> options,
    IConnectionMultiplexer redis,
    ILogger<AiGatewayService> logger)
{
    private readonly AppOptions _options = options.Value;
    private readonly SemaphoreSlim _concurrency = new(options.Value.Ai.MaxConcurrency);
    private static int _failures;
    private static DateTime _openedUntil = DateTime.MinValue;

    public bool Configured => _options.Ai.Enabled && !string.IsNullOrWhiteSpace(_options.Ai.ApiKey);

    public async IAsyncEnumerable<string> StreamAsync(
        long userId, string systemPrompt, string userMessage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!Configured) throw new BizException(ErrorCodes.AiUnavailable, "AI 未启用或未配置 API Key");
        CheckCircuit();

        await _concurrency.WaitAsync(cancellationToken);
        var acquired = true;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.Ai.TimeoutSeconds)));
        var deltas = new List<string>();

        try
        {
            await ConsumeQuotaAsync(userId);
            var payload = JsonSerializer.Serialize(new
            {
                model = _options.Ai.ChatModel,
                stream = true,
                temperature = 0.7,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userMessage },
                },
            });

            using var request = new HttpRequestMessage(HttpMethod.Post,
                _options.Ai.BaseUrl.TrimEnd('/') + "/chat/completions");
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _options.Ai.ApiKey);
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new BizException(ErrorCodes.AiUnavailable, $"AI 服务返回 {(int)response.StatusCode}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            string? line;
            while ((line = await reader.ReadLineAsync(timeout.Token)) is not null)
            {
                if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var data = line[5..].Trim();
                if (data == "[DONE]") break;
                try
                {
                    using var doc = JsonDocument.Parse(data);
                    var delta = doc.RootElement
                        .GetProperty("choices")[0]
                        .GetProperty("delta");
                    if (delta.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
                    {
                        var text = content.GetString();
                        if (!string.IsNullOrEmpty(text)) deltas.Add(text);
                    }
                }
                catch (JsonException)
                {
                    // 忽略非 JSON 心跳帧
                }
            }
            RecordSuccess();
        }
        catch (BizException ex) when (ex.Code == ErrorCodes.AiQuotaExceeded)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI 流式请求失败");
            RecordFailure();
            throw new BizException(ErrorCodes.AiUnavailable, "AI 服务暂不可用");
        }
        finally
        {
            if (acquired) _concurrency.Release();
        }

        foreach (var delta in deltas) yield return delta;
    }

    private async Task ConsumeQuotaAsync(long userId)
    {
        if (_options.Ai.DailyQuota <= 0) return;
        var key = $"yuyue:ai:quota:{DateTime.Today:yyyy-MM-dd}:{userId}";
        try
        {
            var db = redis.GetDatabase();
            var count = await db.StringIncrementAsync(key);
            if (count == 1) await db.KeyExpireAsync(key, TimeSpan.FromDays(1));
            if (count > _options.Ai.DailyQuota)
            {
                throw new BizException(ErrorCodes.AiQuotaExceeded, "今日 AI 提问次数已用完");
            }
        }
        catch (BizException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis AI 配额计数失败，跳过配额限制");
        }
    }

    private void CheckCircuit()
    {
        if (_openedUntil > DateTime.Now)
        {
            throw new BizException(ErrorCodes.AiUnavailable, "AI 服务暂时熔断，请稍后重试");
        }
        if (_openedUntil <= DateTime.Now && _openedUntil != DateTime.MinValue)
        {
            _openedUntil = DateTime.MinValue;
            Interlocked.Exchange(ref _failures, 0);
        }
    }

    private void RecordSuccess()
    {
        Interlocked.Exchange(ref _failures, 0);
        _openedUntil = DateTime.MinValue;
    }

    private void RecordFailure()
    {
        var count = Interlocked.Increment(ref _failures);
        if (count >= Math.Max(1, _options.Ai.FailureThreshold))
        {
            _openedUntil = DateTime.Now.AddSeconds(Math.Max(1, _options.Ai.OpenSeconds));
        }
    }
}
