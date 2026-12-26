using Microsoft.AspNetCore.Mvc;
using RateLedger.Api.Mcp;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Controllers;

public sealed record SetActiveRequest(bool IsActive);
public sealed record SetMaxTenantsRequest(int MaxTenantsAllowed);
public sealed record ResetTempPasswordRequest(string NewTemporaryPassword);

[ApiController]
[Route("api/v1/admin")]
public sealed class AdminController(IAdminService admin) : ControllerBase
{
    [HttpGet("permissions")]
    [HasAnyPermission(Permissions.UsersAllManage, Permissions.RolesAllManage)]
    [NoMcp("Lista sistemskih permisija je meta-podatak za konfiguraciju uloga u web aplikaciji.")]
    public ActionResult<IReadOnlyList<string>> ListPermissions() => Ok(Permissions.All);

    [HttpGet("users")]
    [HasPermission(Permissions.UsersAllManage)]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> ListUsers(CancellationToken ct) =>
        Ok(await admin.ListUsersAsync(ct));

    [HttpPost("users")]
    [HasPermission(Permissions.UsersAllManage)]
    [NoMcp("Kreiranje korisnika sa privremenom lozinkom vrši se isključivo kroz administratorski ekran.")]
    public async Task<ActionResult<AdminUserDto>> CreateUser([FromBody] CreateAdminUserRequest request, CancellationToken ct) =>
        Created(string.Empty, await admin.CreateUserAsync(request, ct));

    [HttpPut("users/{userId:guid}/active")]
    [HasPermission(Permissions.UsersAllManage)]
    public async Task<ActionResult<AdminUserDto>> SetUserActive(Guid userId, [FromBody] SetActiveRequest request, CancellationToken ct) =>
        Ok(await admin.SetUserActiveAsync(userId, request.IsActive, ct));

    [HttpPut("users/{userId:guid}/max-tenants")]
    [HasPermission(Permissions.UsersAllManage)]
    public async Task<ActionResult<AdminUserDto>> SetUserMaxTenants(Guid userId, [FromBody] SetMaxTenantsRequest request, CancellationToken ct) =>
        Ok(await admin.SetUserMaxTenantsAsync(userId, request.MaxTenantsAllowed, ct));

    [HttpPut("users/{userId:guid}/roles")]
    [HasPermission(Permissions.UsersAllManage)]
    public async Task<ActionResult<AdminUserDto>> UpdateUserRoles(Guid userId, [FromBody] UpdateUserRolesRequest request, CancellationToken ct) =>
        Ok(await admin.UpdateUserRolesAndOverridesAsync(userId, request, ct));

    [HttpPost("users/{userId:guid}/tenants")]
    [HasPermission(Permissions.UsersAllManage)]
    public async Task<ActionResult<AdminUserDto>> AssignTenant(Guid userId, [FromBody] AssignTenantAccessRequest request, CancellationToken ct) =>
        Ok(await admin.AssignTenantAccessAsync(userId, request, ct));

    [HttpDelete("users/{userId:guid}/tenants/{tenantId:guid}")]
    [HasPermission(Permissions.UsersAllManage)]
    public async Task<ActionResult<AdminUserDto>> RemoveTenant(Guid userId, Guid tenantId, CancellationToken ct) =>
        Ok(await admin.RemoveTenantAccessAsync(userId, tenantId, ct));

    [HttpPost("users/{userId:guid}/reset-password")]
    [HasPermission(Permissions.UsersAllManage)]
    [NoMcp("Postavljanje privremene lozinke korisnika vrši se isključivo kroz web administraciju.")]
    public async Task<IActionResult> ResetPassword(Guid userId, [FromBody] ResetTempPasswordRequest request, CancellationToken ct)
    {
        await admin.ResetUserPasswordAsync(userId, request.NewTemporaryPassword, ct);
        return NoContent();
    }

    [HttpGet("roles")]
    [HasAnyPermission(Permissions.RolesAllManage, Permissions.UsersAllManage)]
    public async Task<ActionResult<IReadOnlyList<AdminRoleDto>>> ListRoles(CancellationToken ct) =>
        Ok(await admin.ListRolesAsync(ct));

    [HttpPost("roles")]
    [HasPermission(Permissions.RolesAllManage)]
    public async Task<ActionResult<AdminRoleDto>> CreateRole([FromBody] CreateOrUpdateRoleRequest request, CancellationToken ct) =>
        Created(string.Empty, await admin.CreateRoleAsync(request, ct));

    [HttpPut("roles/{roleId:guid}")]
    [HasPermission(Permissions.RolesAllManage)]
    public async Task<ActionResult<AdminRoleDto>> UpdateRole(Guid roleId, [FromBody] CreateOrUpdateRoleRequest request, CancellationToken ct) =>
        Ok(await admin.UpdateRoleAsync(roleId, request, ct));

    [HttpDelete("roles/{roleId:guid}")]
    [HasPermission(Permissions.RolesAllManage)]
    public async Task<IActionResult> DeleteRole(Guid roleId, CancellationToken ct)
    {
        await admin.DeleteRoleAsync(roleId, ct);
        return NoContent();
    }
}
