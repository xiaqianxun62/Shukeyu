using System.Text.Json;
using Microsoft.Extensions.Options;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Configuration;

namespace ShukeyuNet.Api.Services;

/// <summary>微信小程序 code2session；支持 mock 前缀用于本地联调。</summary>
public sealed class WeChatService(IOptions<AppOptions> options, ILogger<WeChatService> logger)
{
    public async Task<string> Code2OpenIdAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new BizException(ErrorCodes.ParamError, "微信 code 不能为空");
        var wx = options.Value.Wx;
        if (wx.MockEnabled && code.StartsWith("mock", StringComparison.OrdinalIgnoreCase))
        {
            return "mock_" + code;
        }
        if (string.IsNullOrWhiteSpace(wx.AppId) || string.IsNullOrWhiteSpace(wx.Secret))
        {
            throw new BizException(ErrorCodes.SystemError, "微信登录未配置");
        }

        var url = $"https://api.weixin.qq.com/sns/jscode2session?appid={Uri.EscapeDataString(wx.AppId)}" +
                  $"&secret={Uri.EscapeDataString(wx.Secret)}&js_code={Uri.EscapeDataString(code)}" +
                  "&grant_type=authorization_code";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var json = await client.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("errcode", out var err) && err.GetInt32() != 0)
            {
                throw new BizException(ErrorCodes.SystemError, "微信登录失败：" + root.GetProperty("errmsg").GetString());
            }
            var openId = root.GetProperty("openid").GetString();
            if (string.IsNullOrWhiteSpace(openId)) throw new BizException(ErrorCodes.SystemError, "微信登录失败：缺少 openid");
            return openId;
        }
        catch (BizException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "微信 code2session 请求失败");
            throw new BizException(ErrorCodes.SystemError, "微信登录服务暂不可用");
        }
    }
}
