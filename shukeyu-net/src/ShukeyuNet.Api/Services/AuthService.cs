using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class AuthService(
    AppDbContext db,
    JwtTokenService tokens,
    PermissionService permissions,
    TokenBlacklist blacklist,
    CaptchaService captcha,
    WeChatService wechat,
    PhotoUploadService uploader)
{
    public async Task<AuthResult> RegisterAsync(RegisterRequest request)
    {
        await VerifyCaptchaAsync(request.CaptchaUuid, request.CaptchaCode);
        var account = request.Account?.Trim() ?? "";
        var name = request.Name?.Trim() ?? "";
        if (account.Length == 0 || name.Length == 0) throw new BizException(ErrorCodes.ParamError, "账号和姓名不能为空");
        if (request.Gender is not (1 or 2)) throw new BizException(ErrorCodes.ParamError, "性别只能为 1 男或 2 女");
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length is < 6 or > 64)
            throw new BizException(ErrorCodes.ParamError, "密码长度需为 6-64");
        if (await db.Users.AnyAsync(u => u.Account == account)) throw new BizException(ErrorCodes.UserExists, "账号已注册");
        await EnsureNameAvailableAsync(name, null);

        var user = new UserEntity
        {
            Account = account,
            Name = name,
            Nickname = NullIfBlank(request.Nickname),
            Gender = request.Gender,
            PasswordHash = PasswordHasher.Hash(request.Password),
            CreateTime = DateTime.Now,
            UpdateTime = DateTime.Now,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await EnsureMemberRoleAsync(user.Id);
        return await BuildResultAsync(user, issueToken: true);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request)
    {
        await VerifyCaptchaAsync(request.CaptchaUuid, request.CaptchaCode);
        var account = request.Account?.Trim() ?? "";
        var user = await db.Users.FirstOrDefaultAsync(u => u.Account == account);
        if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new BizException(ErrorCodes.PasswordError, "账号或密码错误");
        }
        return await BuildResultAsync(user, issueToken: true);
    }

    public async Task<AuthResult> WxLoginAsync(WxLoginRequest request)
    {
        var openId = await wechat.Code2OpenIdAsync(request.Code);
        var user = await db.Users.FirstOrDefaultAsync(u => u.WxOpenid == openId);
        var isNew = false;
        if (user is null)
        {
            var name = string.IsNullOrWhiteSpace(request.NickName)
                ? "微信球友#" + Random.Shared.Next(1000, 10000)
                : request.NickName.Trim();
            user = new UserEntity
            {
                WxOpenid = openId,
                Name = name,
                Gender = 0,
                Avatar = NullIfBlank(request.AvatarUrl),
                CreateTime = DateTime.Now,
                UpdateTime = DateTime.Now,
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            await EnsureMemberRoleAsync(user.Id);
            isNew = true;
        }
        else if (!string.IsNullOrWhiteSpace(request.AvatarUrl))
        {
            user.Avatar = request.AvatarUrl.Trim();
            user.UpdateTime = DateTime.Now;
            await db.SaveChangesAsync();
        }
        return await BuildResultAsync(user, issueToken: true, newUser: isNew);
    }

    public async Task<AuthResult> MeAsync(long userId)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        return await BuildResultAsync(user, issueToken: false);
    }

    public async Task<AuthResult> UpdateProfileAsync(long userId, ProfileUpdateRequest request)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var name = request.Name.Trim();
            await EnsureNameAvailableAsync(name, userId);
            user.Name = name;
        }
        if (request.Nickname is not null) user.Nickname = request.Nickname.Trim();
        if (request.NameDisplay is 0 or 1) user.NameDisplay = request.NameDisplay.Value;
        if (request.Gender.HasValue) user.Gender = request.Gender.Value;
        if (!string.IsNullOrWhiteSpace(request.Account))
        {
            var account = request.Account.Trim();
            if (await db.Users.AnyAsync(u => u.Account == account && u.Id != userId))
                throw new BizException(ErrorCodes.UserExists, "账号已注册");
            user.Account = account;
        }
        if (!string.IsNullOrWhiteSpace(request.Avatar))
        {
            var avatar = request.Avatar.Trim();
            if (!avatar.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !avatar.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !avatar.StartsWith('/'))
            {
                throw new BizException(ErrorCodes.ParamError, "头像地址不合法");
            }
            user.Avatar = avatar;
        }
        user.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return await BuildResultAsync(user, issueToken: false);
    }

    public async Task<AuthResult> ChangePasswordAsync(long userId, ChangePasswordRequest request)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length is < 6 or > 64)
            throw new BizException(ErrorCodes.ParamError, "新密码长度需为 6-64");
        if (!string.IsNullOrEmpty(user.PasswordHash) &&
            !PasswordHasher.Verify(request.OldPassword ?? "", user.PasswordHash))
        {
            throw new BizException(ErrorCodes.OldPasswordError, "原密码错误");
        }
        user.PasswordHash = PasswordHasher.Hash(request.NewPassword);
        user.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        blacklist.MarkPasswordReset(userId, DateTime.Now);
        return await BuildResultAsync(user, issueToken: true);
    }

    public async Task<string> UploadAvatarAsync(long userId, IFormFile file)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        var url = await uploader.UploadAsync(file, $"avatar_{userId}");
        user.Avatar = url;
        user.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return url;
    }

    public void Logout(string? authorization)
    {
        var token = authorization?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true
            ? authorization[7..].Trim()
            : null;
        if (!string.IsNullOrEmpty(token)) blacklist.Revoke(token);
    }

    public async Task<bool> NameAvailableAsync(string? name, long? excludeId)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        var trimmed = name.Trim();
        return !await db.Users.AnyAsync(u => u.Name == trimmed && (!excludeId.HasValue || u.Id != excludeId.Value));
    }

    private async Task VerifyCaptchaAsync(string? uuid, string? code)
    {
        if (string.IsNullOrWhiteSpace(uuid) && string.IsNullOrWhiteSpace(code)) return;
        await captcha.VerifyAsync(uuid, code);
    }

    private async Task EnsureNameAvailableAsync(string name, long? excludeId)
    {
        if (await db.Users.AnyAsync(u => u.Name == name && (!excludeId.HasValue || u.Id != excludeId.Value)))
        {
            throw new BizException(ErrorCodes.NameDuplicate, "姓名已被使用");
        }
    }

    private async Task EnsureMemberRoleAsync(long userId)
    {
        var memberRole = await db.Roles.FirstOrDefaultAsync(r => r.Code == "MEMBER");
        if (memberRole is null) return;
        db.UserRoles.Add(new UserRole { UserId = userId, RoleId = memberRole.Id });
        await db.SaveChangesAsync();
        await permissions.InvalidateAsync(userId);
    }

    private async Task<AuthResult> BuildResultAsync(UserEntity user, bool issueToken, bool? newUser = null)
    {
        string? token = null;
        DateTime? expires = null;
        if (issueToken)
        {
            var issued = tokens.Issue(user.Id);
            token = issued.Token;
            expires = issued.ExpiresAt;
        }
        var codes = await permissions.GetCodesAsync(user.Id);
        return new AuthResult(
            token, expires, user.Id, user.Name, user.Nickname, user.NameDisplay, user.Gender,
            user.Account, !string.IsNullOrEmpty(user.PasswordHash), user.Avatar,
            user.Rating, user.GamesPlayed,
            user.RatingSingles, user.SinglesWin, user.SinglesLoss,
            user.RatingDoubles, user.DoublesWin, user.DoublesLoss,
            user.RatingMixed, user.MixedWin, user.MixedLoss,
            codes, user.IsVerified, newUser);
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
