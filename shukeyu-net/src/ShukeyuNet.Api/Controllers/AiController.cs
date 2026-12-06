using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("ai")]
public sealed class AiController(
    AiService service,
    AiGatewayService gateway,
    CurrentUser current) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [AllowAnonymous]
    [HttpGet("health")]
    public ApiResponse<AiHealthResponseDto> Health([FromQuery] bool ping = false) =>
        ApiResponse<AiHealthResponseDto>.Ok(service.Health(ping));

    [AllowAnonymous]
    [HttpGet("engines")]
    public ApiResponse<object> Engines() => ApiResponse<object>.Ok(new
    {
        tournament = "db-backed",
        rotation = "db-backed",
    });

    [Authorize]
    [HttpPost("chat")]
    public async Task Chat([FromBody] AiChatRequest request)
    {
        var session = await service.StartChatAsync(current.Require(), request);
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        await WriteAsync("meta", session.Meta);

        var buffer = new StringBuilder();
        try
        {
            if (service.ModelConfigured)
            {
                await foreach (var delta in gateway.StreamAsync(session.UserId, session.SystemPrompt, session.UserPrompt))
                {
                    buffer.Append(delta);
                    await WriteAsync("delta", new AiStreamDeltaDto(delta));
                }
            }
            else
            {
                buffer.Append(service.FallbackReply);
                await WriteAsync("delta", new AiStreamDeltaDto(service.FallbackReply));
            }

            var done = await service.CompleteAsync(session, buffer.ToString(), 0);
            await WriteAsync("done", done);
        }
        catch (BizException ex)
        {
            await WriteAsync("error", new AiStreamErrorDto(ex.Code, ex.Message));
        }
        catch (Exception)
        {
            await WriteAsync("error", new AiStreamErrorDto(ErrorCodes.AiUnavailable, "AI 服务暂不可用"));
        }
    }

    [Authorize]
    [HttpGet("conversations")]
    public async Task<ApiResponse<List<AiConversationSummaryDto>>> Conversations() =>
        ApiResponse<List<AiConversationSummaryDto>>.Ok(await service.ListAsync(current.Require()));

    [Authorize]
    [HttpGet("conversations/{id:long}")]
    public async Task<ApiResponse<AiConversationDetailDto>> Conversation(long id) =>
        ApiResponse<AiConversationDetailDto>.Ok(await service.DetailAsync(current.Require(), id));

    [Authorize]
    [OperationLog("AI", "删除会话")]
    [HttpDelete("conversations/{id:long}")]
    public async Task<ApiResponse<object?>> DeleteConversation(long id)
    {
        await service.DeleteAsync(current.Require(), id);
        return ApiResponse.Ok();
    }

    private async Task WriteAsync(string name, object payload)
    {
        await Response.WriteAsync($"event: {name}\ndata: {JsonSerializer.Serialize(payload, JsonOptions)}\n\n");
        await Response.Body.FlushAsync();
    }
}
