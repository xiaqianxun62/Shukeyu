using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Dtos;
using ShukeyuNet.Api.Services;

namespace ShukeyuNet.Api.Controllers;

[ApiController]
[Route("users")]
[Authorize]
public sealed class UsersController(UserService service, PermissionService permissions, CurrentUser current) : ControllerBase
{
    [HttpGet]
    public async Task<ApiResponse<List<UserDto>>> List()
    {
        await RequireManageAsync();
        return ApiResponse<List<UserDto>>.Ok(await service.ListAsync());
    }

    [HttpGet("roles")]
    public async Task<ApiResponse<List<RoleViewDto>>> Roles()
    {
        await RequireManageAsync();
        return ApiResponse<List<RoleViewDto>>.Ok(await service.RolesAsync());
    }

    [HttpGet("roles/permissions")]
    public async Task<ApiResponse<List<RolePermissionViewDto>>> RolePermissions()
    {
        await RequireManageAsync();
        return ApiResponse<List<RolePermissionViewDto>>.Ok(await service.RolePermissionMatrixAsync());
    }

    [HttpGet("{id:long}/roles")]
    public async Task<ApiResponse<List<string>>> UserRoles(long id)
    {
        await RequireManageAsync();
        return ApiResponse<List<string>>.Ok(await service.UserRolesAsync(id));
    }

    [HttpGet("{id:long}")]
    public async Task<ApiResponse<UserDto>> Get(long id)
    {
        await RequireManageAsync();
        return ApiResponse<UserDto>.Ok(await service.GetAsync(id));
    }

    [HttpPut("{id:long}/roles")]
    public async Task<ApiResponse<List<string>>> AssignRoles(long id, [FromBody] AssignRolesRequest request)
    {
        await RequireManageAsync();
        return ApiResponse<List<string>>.Ok(await service.AssignRolesAsync(id, request, current.Require()));
    }

    [HttpPut("{id:long}/reset-password")]
    public async Task<ApiResponse<object?>> ResetPassword(long id)
    {
        await RequireManageAsync();
        await service.ResetPasswordAsync(id, current.Require());
        return ApiResponse.Ok();
    }

    private async Task RequireManageAsync() =>
        await permissions.RequireAsync(current.Require(), PermissionService.ManageUsers);
}
