using RateLedger.Domain.Entities;

namespace RateLedger.Application.Abstractions;

public sealed record UserTenantAccessDto(
    Guid TenantId,
    string TenantName,
    string TenantCode,
    TenantAccessLevel AccessLevel);

public sealed record UserPermissionOverrideDto(
    string Permission,
    bool IsGrant);

public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string FullName,
    bool IsActive,
    bool MustChangePassword,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Roles,
    IReadOnlyList<UserPermissionOverrideDto> PermissionOverrides,
    IReadOnlyList<UserTenantAccessDto> TenantAccesses,
    int MaxTenantsAllowed = 1);

public sealed record CreateAdminUserRequest(
    string Email,
    string FullName,
    string TemporaryPassword,
    IReadOnlyList<string> Roles,
    int MaxTenantsAllowed = 1);

public sealed record UpdateUserRolesRequest(
    IReadOnlyList<string> Roles,
    IReadOnlyList<UserPermissionOverrideDto>? PermissionOverrides = null);

public sealed record AssignTenantAccessRequest(
    Guid TenantId,
    TenantAccessLevel AccessLevel = TenantAccessLevel.Full);

public sealed record AdminRoleDto(
    Guid Id,
    string Name,
    string Description,
    bool IsSystem,
    int UserCount,
    IReadOnlyList<string> Permissions);

public sealed record CreateOrUpdateRoleRequest(
    string Name,
    string Description,
    IReadOnlyList<string> Permissions);

public interface IAdminService
{
    Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(CancellationToken ct = default);
    Task<AdminUserDto> CreateUserAsync(CreateAdminUserRequest request, CancellationToken ct = default);
    Task<AdminUserDto> SetUserActiveAsync(Guid userId, bool isActive, CancellationToken ct = default);
    Task<AdminUserDto> SetUserMaxTenantsAsync(Guid userId, int maxTenantsAllowed, CancellationToken ct = default);
    Task<AdminUserDto> UpdateUserRolesAndOverridesAsync(Guid userId, UpdateUserRolesRequest request, CancellationToken ct = default);
    Task<AdminUserDto> AssignTenantAccessAsync(Guid userId, AssignTenantAccessRequest request, CancellationToken ct = default);
    Task<AdminUserDto> RemoveTenantAccessAsync(Guid userId, Guid tenantId, CancellationToken ct = default);
    Task ResetUserPasswordAsync(Guid userId, string newTemporaryPassword, CancellationToken ct = default);

    Task<IReadOnlyList<AdminRoleDto>> ListRolesAsync(CancellationToken ct = default);
    Task<AdminRoleDto> CreateRoleAsync(CreateOrUpdateRoleRequest request, CancellationToken ct = default);
    Task<AdminRoleDto> UpdateRoleAsync(Guid roleId, CreateOrUpdateRoleRequest request, CancellationToken ct = default);
    Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default);
}
