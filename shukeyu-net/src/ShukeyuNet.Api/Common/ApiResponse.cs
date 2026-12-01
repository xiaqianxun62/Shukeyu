namespace ShukeyuNet.Api.Common;

/// <summary>与现有前端保持一致的统一响应契约：{ code, message, data }，成功 code=0。</summary>
public sealed class ApiResponse<T>
{
    public int Code { get; init; }
    public string Message { get; init; } = "ok";
    public T? Data { get; init; }

    public static ApiResponse<T> Ok(T? data) => new() { Code = 0, Message = "ok", Data = data };
    public static ApiResponse<T> Fail(int code, string message) => new() { Code = code, Message = message };
}

public static class ApiResponse
{
    public static ApiResponse<object?> Ok(object? data = null) => ApiResponse<object?>.Ok(data);
    public static ApiResponse<object?> Fail(int code, string message) => ApiResponse<object?>.Fail(code, message);
}

public static class ErrorCodes
{
    public const int ParamError = 400;
    public const int Unauthorized = 401;
    public const int Forbidden = 403;
    public const int NotFound = 404;
    public const int UserExists = 1001;
    public const int PasswordError = 1003;
    public const int NameDuplicate = 1004;
    public const int OldPasswordError = 1005;
    public const int GameFull = 2001;
    public const int AlreadyRegistered = 2003;
    public const int AiUnavailable = 6001;
    public const int AiQuotaExceeded = 6002;
    public const int SystemError = 500;
}

public sealed class BizException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}

public sealed class Pagination
{
    public int Page { get; init; } = 1;
    public int Size { get; init; } = 20;
}
