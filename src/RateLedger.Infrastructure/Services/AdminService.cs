using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Common;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Persistence;

namespace RateLedger.Infrastructure.Services;

public sealed class AdminService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    RoleManager<AppRole> roleManager,
    IAuditService audit) : IAdminService
{
    public async Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(CancellationToken ct = default)
    {
        var users = await db.Users
            .AsNoTracking()
            .Include(u => u.PermissionOverrides)
            .Include(u => u.TenantAccesses).ThenInclude(a => a.Tenant)
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

        var rolesById = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name ?? string.Empty, ct);
        var userRoles = await db.UserRoles.AsNoTracking().ToListAsync(ct);
        var rolesByUser = userRoles.GroupBy(ur => ur.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => rolesById.GetValueOrDefault(x.RoleId, string.Empty)).Where(n => !string.IsNullOrEmpty(n)).OrderBy(n => n).ToList());

        return users.Select(u => new AdminUserDto(
            u.Id,
            u.Email ?? string.Empty,
            u.FullName,
            u.IsActive,
            u.MustChangePassword,
            u.CreatedAt,
            rolesByUser.GetValueOrDefault(u.Id, []),
            u.PermissionOverrides.OrderBy(o => o.Permission).Select(o => new UserPermissionOverrideDto(o.Permission, o.IsGrant)).ToList(),
            u.TenantAccesses.OrderBy(a => a.Tenant.Name).Select(a => new UserTenantAccessDto(a.TenantId, a.Tenant.Name, a.Tenant.Code, a.AccessLevel)).ToList(),
            u.MaxTenantsAllowed)).ToList();
    }

    public async Task<AdminUserDto> CreateUserAsync(CreateAdminUserRequest request, CancellationToken ct = default)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        var fullName = request.FullName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw DomainException.Validation("INVALID_EMAIL", "Unesite ispravnu e-mail adresu.");
        if (fullName.Length < 2)
            throw DomainException.Validation("INVALID_NAME", "Unesite ime i prezime korisnika.");
        if (string.IsNullOrWhiteSpace(request.TemporaryPassword) || request.TemporaryPassword.Length < 8)
            throw DomainException.Validation("PASSWORD_TOO_SHORT", "Privremena lozinka mora imati najmanje 8 znakova (veliko, malo slovo i broj).");

        if (await userManager.FindByEmailAsync(email) is not null)
            throw DomainException.Conflict("USER_EMAIL_EXISTS", "Korisnik sa ovom e-mail adresom već postoji.");

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            IsActive = true,
            MustChangePassword = true,
            IsLinkedToProfile = true,
            MaxTenantsAllowed = Math.Clamp(request.MaxTenantsAllowed, 1, 500),
            CreatedAt = DateTimeOffset.UtcNow
        };

        var createRes = await userManager.CreateAsync(user, request.TemporaryPassword);
        if (!createRes.Succeeded)
            throw DomainException.Validation("USER_CREATE_FAILED", string.Join(" ", createRes.Errors.Select(e => e.Description)));

        foreach (var roleName in request.Roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (await roleManager.RoleExistsAsync(roleName))
                await userManager.AddToRoleAsync(user, roleName);
        }

        await audit.LogAsync("AppUser", user.Id.ToString(), "Created",
            changes: new { user.Email, user.FullName, request.Roles, user.MaxTenantsAllowed }, ct: ct);

        return await LoadSingleUserDtoAsync(user.Id, ct);
    }

    public async Task<AdminUserDto> SetUserActiveAsync(Guid userId, bool isActive, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw DomainException.NotFound("USER_NOT_FOUND", "Korisnik nije pronađen.");

        user.IsActive = isActive;
        await userManager.UpdateAsync(user);
        await audit.LogAsync("AppUser", user.Id.ToString(), isActive ? "Activated" : "Deactivated", ct: ct);

        return await LoadSingleUserDtoAsync(userId, ct);
    }

    public async Task<AdminUserDto> SetUserMaxTenantsAsync(Guid userId, int maxTenantsAllowed, CancellationToken ct = default)
    {
        if (maxTenantsAllowed < 1 || maxTenantsAllowed > 500)
            throw DomainException.Validation("INVALID_QUOTA", "Dozvoljeni broj firmi mora biti između 1 i 500.");

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw DomainException.NotFound("USER_NOT_FOUND", "Korisnik nije pronađen.");

        user.MaxTenantsAllowed = maxTenantsAllowed;
        await userManager.UpdateAsync(user);
        await audit.LogAsync("AppUser", user.Id.ToString(), "MaxTenantsUpdated",
            changes: new { maxTenantsAllowed }, ct: ct);

        return await LoadSingleUserDtoAsync(userId, ct);
    }

    public async Task<AdminUserDto> UpdateUserRolesAndOverridesAsync(Guid userId, UpdateUserRolesRequest request, CancellationToken ct = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw DomainException.NotFound("USER_NOT_FOUND", "Korisnik nije pronađen.");

        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Count > 0)
            await userManager.RemoveFromRolesAsync(user, currentRoles);

        foreach (var roleName in request.Roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (await roleManager.RoleExistsAsync(roleName))
                await userManager.AddToRoleAsync(user, roleName);
        }

        if (request.PermissionOverrides is not null)
        {
            var existing = await db.UserPermissionOverrides.Where(o => o.UserId == userId).ToListAsync(ct);
            db.UserPermissionOverrides.RemoveRange(existing);

            foreach (var ov in request.PermissionOverrides.Where(o => Permissions.Exists(o.Permission)))
            {
                db.UserPermissionOverrides.Add(new UserPermissionOverride
                {
                    UserId = userId,
                    Permission = ov.Permission,
                    IsGrant = ov.IsGrant
                });
            }
            await db.SaveChangesAsync(ct);
        }

        await audit.LogAsync("AppUser", userId.ToString(), "RolesUpdated",
            changes: new { request.Roles, request.PermissionOverrides }, ct: ct);

        return await LoadSingleUserDtoAsync(userId, ct);
    }

    public async Task<AdminUserDto> AssignTenantAccessAsync(Guid userId, AssignTenantAccessRequest request, CancellationToken ct = default)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId, ct))
            throw DomainException.NotFound("USER_NOT_FOUND", "Korisnik nije pronađen.");
        if (!await db.Tenants.AnyAsync(t => t.Id == request.TenantId, ct))
            throw DomainException.NotFound("TENANT_NOT_FOUND", "Firma nije pronađena.");

        var existing = await db.UserTenantAccesses.FirstOrDefaultAsync(a => a.UserId == userId && a.TenantId == request.TenantId, ct);
        if (existing is null)
        {
            db.UserTenantAccesses.Add(new UserTenantAccess
            {
                UserId = userId,
                TenantId = request.TenantId,
                AccessLevel = request.AccessLevel,
                AssignedAt = DateTimeOffset.UtcNow
            });
        }
        else
        {
            existing.AccessLevel = request.AccessLevel;
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("UserTenantAccess", userId.ToString(), "Assigned", request.TenantId,
            changes: new { request.AccessLevel }, ct: ct);

        return await LoadSingleUserDtoAsync(userId, ct);
    }

    public async Task<AdminUserDto> RemoveTenantAccessAsync(Guid userId, Guid tenantId, CancellationToken ct = default)
    {
        var existing = await db.UserTenantAccesses.FirstOrDefaultAsync(a => a.UserId == userId && a.TenantId == tenantId, ct);
        if (existing is not null)
        {
            db.UserTenantAccesses.Remove(existing);
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("UserTenantAccess", userId.ToString(), "Removed", tenantId, ct: ct);
        }

        return await LoadSingleUserDtoAsync(userId, ct);
    }

    public async Task ResetUserPasswordAsync(Guid userId, string newTemporaryPassword, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(newTemporaryPassword) || newTemporaryPassword.Length < 8)
            throw DomainException.Validation("PASSWORD_TOO_SHORT", "Nova privremena lozinka mora imati najmanje 8 znakova.");

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw DomainException.NotFound("USER_NOT_FOUND", "Korisnik nije pronađen.");

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var res = await userManager.ResetPasswordAsync(user, token, newTemporaryPassword);
        if (!res.Succeeded)
            throw DomainException.Validation("PASSWORD_RESET_FAILED", string.Join(" ", res.Errors.Select(e => e.Description)));

        user.MustChangePassword = true;
        await userManager.UpdateAsync(user);
        await audit.LogAsync("AppUser", userId.ToString(), "PasswordResetByAdmin", ct: ct);
    }

    public async Task<IReadOnlyList<AdminRoleDto>> ListRolesAsync(CancellationToken ct = default)
    {
        var roles = await db.Roles.AsNoTracking().Include(r => r.RolePermissions).OrderBy(r => r.Name).ToListAsync(ct);
        var counts = await db.UserRoles.AsNoTracking().GroupBy(ur => ur.RoleId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return roles.Select(r => new AdminRoleDto(
            r.Id,
            r.Name ?? string.Empty,
            r.Description,
            r.IsSystem,
            counts.GetValueOrDefault(r.Id, 0),
            r.RolePermissions.Select(p => p.Permission).OrderBy(p => p).ToList())).ToList();
    }

    public async Task<AdminRoleDto> CreateRoleAsync(CreateOrUpdateRoleRequest request, CancellationToken ct = default)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length < 2)
            throw DomainException.Validation("INVALID_ROLE_NAME", "Unesite naziv uloge (najmanje 2 znaka).");

        if (await roleManager.FindByNameAsync(name) is not null)
            throw DomainException.Conflict("ROLE_EXISTS", "Uloga sa ovim nazivom već postoji.");

        var role = new AppRole { Name = name, Description = request.Description?.Trim() ?? string.Empty, IsSystem = false };
        var res = await roleManager.CreateAsync(role);
        if (!res.Succeeded)
            throw DomainException.Validation("ROLE_CREATE_FAILED", string.Join(" ", res.Errors.Select(e => e.Description)));

        foreach (var p in request.Permissions.Where(Permissions.Exists).Distinct(StringComparer.Ordinal))
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Permission = p });

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("AppRole", role.Id.ToString(), "Created", changes: new { role.Name, request.Permissions }, ct: ct);

        return (await ListRolesAsync(ct)).First(r => r.Id == role.Id);
    }

    public async Task<AdminRoleDto> UpdateRoleAsync(Guid roleId, CreateOrUpdateRoleRequest request, CancellationToken ct = default)
    {
        var role = await db.Roles.Include(r => r.RolePermissions).FirstOrDefaultAsync(r => r.Id == roleId, ct)
            ?? throw DomainException.NotFound("ROLE_NOT_FOUND", "Uloga nije pronađena.");

        if (!role.IsSystem && !string.IsNullOrWhiteSpace(request.Name))
        {
            role.Name = request.Name.Trim();
            role.NormalizedName = role.Name.ToUpperInvariant();
        }
        role.Description = request.Description?.Trim() ?? string.Empty;

        db.RolePermissions.RemoveRange(role.RolePermissions);
        foreach (var p in request.Permissions.Where(Permissions.Exists).Distinct(StringComparer.Ordinal))
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Permission = p });

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("AppRole", role.Id.ToString(), "Updated", changes: new { role.Name, request.Permissions }, ct: ct);

        return (await ListRolesAsync(ct)).First(r => r.Id == role.Id);
    }

    public async Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId, ct)
            ?? throw DomainException.NotFound("ROLE_NOT_FOUND", "Uloga nije pronađena.");

        if (role.IsSystem)
            throw DomainException.PreconditionFailed("SYSTEM_ROLE_LOCKED", "Sistemske uloge nije moguće obrisati.");

        await roleManager.DeleteAsync(role);
        await audit.LogAsync("AppRole", roleId.ToString(), "Deleted", changes: new { role.Name }, ct: ct);
    }

    private async Task<AdminUserDto> LoadSingleUserDtoAsync(Guid userId, CancellationToken ct) =>
        (await ListUsersAsync(ct)).First(u => u.Id == userId);
}
