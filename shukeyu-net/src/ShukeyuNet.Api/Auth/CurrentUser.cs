using System.Security.Claims;

namespace ShukeyuNet.Api.Auth;

public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    public long? UserId
    {
        get
        {
            var value = accessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                        ?? accessor.HttpContext?.User?.FindFirst("sub")?.Value;
            return long.TryParse(value, out var id) ? id : null;
        }
    }

    public long Require() => UserId ?? throw new Common.BizException(Common.ErrorCodes.Unauthorized, "未登录或登录已过期");
}
