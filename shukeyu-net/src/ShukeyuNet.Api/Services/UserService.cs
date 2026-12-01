using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class UserService(AppDbContext db, PermissionService permissions, TokenBlacklist blacklist)
{
    private static readonly string[] RoleOrder = ["MEMBER", "OFFICER", "PRESIDENT", "ADMIN"];

    public async Task<List<UserDto>> ListAsync()
    {
        var rows = await db.Users.OrderBy(x => x.Id).ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<UserDto> GetAsync(long id)
    {
        var row = await db.Users.FirstOrDefaultAsync(x => x.Id == id)
                  ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        return ToDto(row);
    }

    public async Task<List<RoleViewDto>> RolesAsync() =>
        await RoleQuery().OrderBy(x => Array.IndexOf(RoleOrder, x.Code))
            .Select(x => new RoleViewDto(x.Code, x.Name)).ToListAsync();

    public async Task<List<RolePermissionViewDto>> RolePermissionMatrixAsync()
    {
        var roles = await RoleQuery().OrderBy(x => Array.IndexOf(RoleOrder, x.Code)).ToListAsync();
        var result = new List<RolePermissionViewDto>();
        foreach (var role in roles)
        {
            var codes = await (from rp in db.RolePermissions
                               join p in db.Permissions on rp.PermissionId equals p.Id
                               where rp.RoleId == role.Id
                               orderby p.Code
                               select new PermissionViewDto(p.Code, p.Name)).ToListAsync();
            result.Add(new RolePermissionViewDto(role.Code, role.Name, codes));
        }
        return result;
    }

    public async Task<List<string>> UserRolesAsync(long userId)
    {
        _ = await db.Users.FirstOrDefaultAsync(x => x.Id == userId)
            ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        return await (from ur in db.UserRoles
                      join r in db.Roles on ur.RoleId equals r.Id
                      where ur.UserId == userId
                      orderby r.Sort
                      select r.Code).ToListAsync();
    }

    public async Task<List<string>> AssignRolesAsync(long targetUserId, AssignRolesRequest request, long operatorId)
    {
        var target = await db.Users.FirstOrDefaultAsync(x => x.Id == targetUserId)
                     ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        if (targetUserId == operatorId) throw new BizException(ErrorCodes.ParamError, "不能修改自己的角色");

        var roles = await db.Roles.ToListAsync();
        var selected = new List<Role>();
        if (request.Roles is { Count: > 0 })
        {
            selected = roles.Where(r => request.Roles.Contains(r.Code)).ToList();
            if (selected.Count != request.Roles.Distinct().Count())
                throw new BizException(ErrorCodes.ParamError, "角色不存在");
        }
        else if (request.RoleIds is { Count: > 0 })
        {
            selected = roles.Where(r => request.RoleIds.Contains(r.Id)).ToList();
            if (selected.Count != request.RoleIds.Distinct().Count())
                throw new BizException(ErrorCodes.ParamError, "角色不存在");
        }

        var operatorCodes = await permissions.GetCodesAsync(operatorId);
        var operatorIsAdmin = operatorCodes.Contains(PermissionService.ManageUsers) &&
                              await db.UserRoles.AnyAsync(ur => ur.UserId == operatorId &&
                                  db.Roles.Any(r => r.Id == ur.RoleId && r.Code == "ADMIN"));
        var hasAdmin = selected.Any(r => r.Code == "ADMIN");
        if (hasAdmin && !operatorIsAdmin) throw new BizException(ErrorCodes.Forbidden, "仅管理员可授予 ADMIN 角色");
        var oldAdminCount = await (from ur in db.UserRoles
                                   join r in db.Roles on ur.RoleId equals r.Id
                                   where r.Code == "ADMIN" && ur.UserId != targetUserId
                                   select ur.UserId).CountAsync();
        if (!hasAdmin && target.WxOpenid is null && oldAdminCount == 0)
        {
            throw new BizException(ErrorCodes.ParamError, "至少需要保留一名管理员");
        }

        var existing = await db.UserRoles.Where(x => x.UserId == targetUserId).ToListAsync();
        db.UserRoles.RemoveRange(existing);
        db.UserRoles.AddRange(selected.Select(r => new UserRole { UserId = targetUserId, RoleId = r.Id }));
        await db.SaveChangesAsync();
        await permissions.InvalidateAsync(targetUserId);
        return selected.OrderBy(r => Array.IndexOf(RoleOrder, r.Code)).Select(r => r.Code).ToList();
    }

    public async Task ResetPasswordAsync(long userId, long operatorId)
    {
        var row = await db.Users.FirstOrDefaultAsync(x => x.Id == userId)
                  ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        if (string.IsNullOrWhiteSpace(row.WxOpenid))
        {
            row.PasswordHash = PasswordHasher.Hash("123456");
            row.UpdateTime = DateTime.Now;
            await db.SaveChangesAsync();
        }
        blacklist.MarkPasswordReset(userId, DateTime.Now);
        _ = operatorId;
    }

    private IQueryable<Role> RoleQuery() => db.Roles.Where(r => RoleOrder.Contains(r.Code));

    private static UserDto ToDto(UserEntity x) => new(
        x.Id, x.Account, x.Name, x.Nickname, x.Gender, x.Avatar,
        x.Rating, x.GamesPlayed, x.IsVerified, x.NameDisplay,
        x.WinCount, x.LossCount, x.CreateTime, x.UpdateTime);
}
