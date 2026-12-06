using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Configuration;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>AI 会话：归属校验、知识库引用、消息落库与 SSE 元数据编排。</summary>
public sealed class AiService(
    AppDbContext db,
    AiKnowledgeService knowledge,
    AiGatewayService gateway,
    AiDataToolService dataTools,
    IOptions<AppOptions> options)
{
    public async Task<List<AiConversationSummaryDto>> ListAsync(long userId) =>
        await db.AiConversations.Where(x => x.UserId == userId)
            .OrderByDescending(x => x.LastMessageAt).ThenByDescending(x => x.Id).Take(30)
            .Select(x => new AiConversationSummaryDto(x.Id, x.Title, x.MessageCount, x.LastMessageAt, x.CreateTime))
            .ToListAsync();

    public async Task<AiConversationDetailDto> DetailAsync(long userId, long id)
    {
        var conversation = await OwnedAsync(userId, id);
        var messages = await db.AiMessages.Where(x => x.ConversationId == id)
            .OrderBy(x => x.Id).Take(100)
            .Select(x => new AiMessageItemDto(
                x.Id, x.Role, x.Content, ParseList(x.Citations), ParseList(x.Tools),
                x.TotalTokens, x.LatencyMs, x.CreateTime))
            .ToListAsync();
        return new AiConversationDetailDto(ToSummary(conversation), messages);
    }

    public async Task DeleteAsync(long userId, long id)
    {
        var conversation = await OwnedAsync(userId, id);
        conversation.Deleted = true;
        conversation.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public AiHealthResponseDto Health(bool ping)
    {
        var ai = options.Value.Ai;
        var configured = gateway.Configured;
        var status = !ai.Enabled ? "DISABLED" : !configured ? "UNCONFIGURED" : "UP";
        return new AiHealthResponseDto(
            ai.Enabled, ai.Provider, ai.ChatModel, true, configured, status,
            ping && configured ? 0 : null,
            status == "UP" ? "AI 配置可用" : "AI 未启用或未配置 API Key",
            DateTime.Now);
    }

    public async Task<ChatSession> StartChatAsync(long userId, AiChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message)) throw new BizException(ErrorCodes.ParamError, "消息不能为空");
        if (request.Message.Length > 1000) throw new BizException(ErrorCodes.ParamError, "消息不能超过 1000 字");

        AiConversation conversation;
        if (request.ConversationId.HasValue)
        {
            conversation = await OwnedAsync(userId, request.ConversationId.Value);
        }
        else
        {
            var title = request.Message.Trim().Replace('\n', ' ');
            if (title.Length > 30) title = title[..30] + "…";
            conversation = new AiConversation
            {
                UserId = userId, Title = title, MessageCount = 0,
                CreateTime = DateTime.Now, UpdateTime = DateTime.Now,
            };
            db.AiConversations.Add(conversation);
            await db.SaveChangesAsync();
        }

        var history = await db.AiMessages.Where(x => x.ConversationId == conversation.Id)
            .OrderByDescending(x => x.Id).Take(6)
            .Select(x => x.Role + ": " + x.Content)
            .ToListAsync();
        history.Reverse();

        db.AiMessages.Add(new AiMessage
        {
            ConversationId = conversation.Id, UserId = userId, Role = "USER",
            Content = request.Message.Trim(), CreateTime = DateTime.Now,
        });

        var citations = knowledge.Search(request.Message, 3);
        var toolRun = await dataTools.ExecuteAsync(userId, request.Message);
        var tools = toolRun.Names;
        var systemPrompt = knowledge.BuildSystemPrompt(citations, tools);
        if (toolRun.Facts.Count > 0)
            systemPrompt += "\n\n【实时数据（来自系统，非知识库）】\n" + string.Join("\n", toolRun.Facts);
        var userPrompt = history.Count == 0
            ? request.Message.Trim()
            : "历史对话:\n" + string.Join('\n', history) + "\n\n当前问题:\n" + request.Message.Trim();

        var meta = new AiStreamMetaDto(conversation.Id, conversation.Title, citations, tools, toolRun.Facts);
        return new ChatSession(conversation.Id, userId, meta, systemPrompt, userPrompt, Stopwatch.StartNew());
    }

    public async Task<AiStreamDoneDto> CompleteAsync(ChatSession session, string content, int totalTokens)
    {
        var now = DateTime.Now;
        session.Stopwatch.Stop();
        var latency = (int)Math.Max(0, session.Stopwatch.ElapsedMilliseconds);
        var assistant = new AiMessage
        {
            ConversationId = session.ConversationId, UserId = session.UserId, Role = "ASSISTANT",
            Content = content.Trim(), Tools = string.Join(',', session.Meta.Tools),
            TotalTokens = totalTokens, LatencyMs = latency, CreateTime = now,
        };
        db.AiMessages.Add(assistant);

        var conversation = await db.AiConversations.FirstOrDefaultAsync(x => x.Id == session.ConversationId);
        if (conversation is not null)
        {
            conversation.MessageCount += 2;
            conversation.LastMessageAt = now;
            conversation.UpdateTime = now;
        }
        db.AiUsageLogs.Add(new AiUsageLog
        {
            UserId = session.UserId, Scene = "chat", Provider = options.Value.Ai.Provider,
            Model = options.Value.Ai.ChatModel, Success = true,
            TotalTokens = totalTokens, LatencyMs = latency, CreateTime = now,
        });
        await db.SaveChangesAsync();
        return new AiStreamDoneDto(session.ConversationId, assistant.Id, totalTokens, latency);
    }

    public bool ModelConfigured => gateway.Configured;

    public string FallbackReply => ModelConfigured
        ? "AI 服务暂不可用，请稍后重试。"
        : "AI 当前未启用或未配置 API Key，会话已保存。请在配置 AI_API_KEY 后重试。";

    private async Task<AiConversation> OwnedAsync(long userId, long id) =>
        await db.AiConversations.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId)
        ?? throw new BizException(ErrorCodes.NotFound, "会话不存在");

    private static List<string> DetectTools(string message)
    {
        var tools = new List<string>();
        if (message.Contains("我") && (message.Contains("积分") || message.Contains("分") || message.Contains("战绩")))
            tools.Add("MY_RATING");
        if (message.Contains("我") && (message.Contains("球局") || message.Contains("报名")))
            tools.Add("MY_GAMES");
        if (message.Contains("最近") || message.Contains("即将") || message.Contains("有什么球局"))
            tools.Add("UPCOMING_GAMES");
        return tools.Take(2).ToList();
    }

    private static AiConversationSummaryDto ToSummary(AiConversation x) =>
        new(x.Id, x.Title, x.MessageCount, x.LastMessageAt, x.CreateTime);

    private static List<string> ParseList(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public sealed record ChatSession(
        long ConversationId,
        long UserId,
        AiStreamMetaDto Meta,
        string SystemPrompt,
        string UserPrompt,
        Stopwatch Stopwatch);
}
