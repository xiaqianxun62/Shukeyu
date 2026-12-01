namespace ShukeyuNet.Api.Configuration;

public sealed class AppOptions
{
    public const string SectionName = "Shukeyu";

    public JwtOptions Jwt { get; init; } = new();
    public UploadOptions Upload { get; init; } = new();
    public RedisOptions Redis { get; init; } = new();
    public WxOptions Wx { get; init; } = new();
    public AiOptions Ai { get; init; } = new();
}

public sealed class JwtOptions
{
    public string Secret { get; init; } = "change-me-in-production-please-use-at-least-32-chars";
    public string Issuer { get; init; } = "shukeyu";
    public string Audience { get; init; } = "shukeyu-app";
    public int ExpireHours { get; init; } = 72;
}

public sealed class UploadOptions
{
    public string Dir { get; init; } = "uploads";
    public string UrlPrefix { get; init; } = "/uploads";
    public long MaxSize { get; init; } = 10 * 1024 * 1024;
}

public sealed class RedisOptions
{
    public string Configuration { get; init; } = "localhost:6379,abortConnect=false";
}

public sealed class WxOptions
{
    public string AppId { get; init; } = "";
    public string Secret { get; init; } = "";
    public bool MockEnabled { get; init; } = true;
}

public sealed class AiOptions
{
    public bool Enabled { get; init; }
    public string Provider { get; init; } = "deepseek";
    public string ChatModel { get; init; } = "deepseek-chat";
    public string ApiKey { get; init; } = "";
    public string BaseUrl { get; init; } = "https://api.deepseek.com";
    public int TimeoutSeconds { get; init; } = 20;
    public int MaxConcurrency { get; init; } = 8;
    public int DailyQuota { get; init; } = 30;
    public int FailureThreshold { get; init; } = 5;
    public int OpenSeconds { get; init; } = 60;
    public int MaxAttempts { get; init; } = 2;
    public int RetryBackoffMs { get; init; } = 800;
}
