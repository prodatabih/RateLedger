using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Common;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;

namespace RateLedger.Application.Services;

public sealed record TenantDto(
    Guid Id,
    string Code,
    string Name,
    string TaxIdJib,
    Jurisdiction Jurisdiction,
    string Currency,
    string? Address,
    string? City,
    bool IsActive,
    [property: NotForChat] string? InternalNotes,
    DateTimeOffset CreatedAt);

public sealed record CreateTenantRequest(
    string Code,
    string Name,
    string TaxIdJib,
    Jurisdiction Jurisdiction = Jurisdiction.FBiH,
    string Currency = "BAM",
    string? Address = null,
    string? City = null,
    string? InternalNotes = null);

public sealed record UpdateTenantRequest(
    string Name,
    Jurisdiction Jurisdiction,
    string Currency,
    string? Address,
    string? City,
    bool IsActive,
    string? InternalNotes);

public sealed class TenantService(
    IAppDbContext db,
    ICurrentUser currentUser,
    ITenantScopeService scopeService,
    IAuditService audit)
{
    public async Task<IReadOnlyList<TenantDto>> ListAsync(string? search = null, CancellationToken ct = default)
    {
        var query = scopeService.ApplyTenantReadFilter(db.Tenants.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(t =>
                t.Name.ToLower().Contains(term) ||
                t.Code.ToLower().Contains(term) ||
                t.TaxIdJib.ToLower().Contains(term));
        }

        return await query
            .OrderBy(t => t.Name)
            .Select(t => ToDto(t))
            .ToListAsync(ct);
    }

    public async Task<TenantDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var tenant = await scopeService.RequireTenantReadAccessAsync(id, ct);
        return ToDto(tenant);
    }

    public async Task<TenantDto> CreateAsync(CreateTenantRequest request, CancellationToken ct = default)
    {
        var code = request.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = request.Name?.Trim() ?? string.Empty;
        var jib = request.TaxIdJib?.Trim() ?? string.Empty;
        var currency = string.IsNullOrWhiteSpace(request.Currency) ? "BAM" : request.Currency.Trim().ToUpperInvariant();

        if (code.Length is < 2 or > 32)
            throw DomainException.Validation("TENANT_CODE_INVALID", "Šifra firme mora imati između 2 i 32 znaka.");
        if (name.Length is < 2 or > 250)
            throw DomainException.Validation("TENANT_NAME_INVALID", "Naziv firme mora imati između 2 i 250 znakova.");
        if (jib.Length is < 8 or > 16 || !jib.All(char.IsDigit))
            throw DomainException.Validation("TENANT_JIB_INVALID", "JIB mora sadržavati između 8 i 16 cifara.");
        if (currency.Length != 3)
            throw DomainException.Validation("TENANT_CURRENCY_INVALID", "Valuta mora biti troslovna ISO oznaka (npr. BAM, EUR).");

        var isGlobal = currentUser.HasPermission(Permissions.TenantsAllWrite);
        if (!isGlobal)
        {
            var userId = currentUser.UserId ?? throw DomainException.Forbidden();
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct)
                ?? throw DomainException.Forbidden();
            var currentCount = await db.UserTenantAccesses.CountAsync(a => a.UserId == userId, ct);
            if (currentCount >= user.MaxTenantsAllowed)
                throw DomainException.Forbidden("TENANT_QUOTA_EXCEEDED",
                    $"Dostigli ste dozvoljeni limit firmi ({user.MaxTenantsAllowed}). Obratite se administratoru za povećanje kvote.");
        }

        if (await db.Tenants.AsNoTracking().AnyAsync(t => t.Code == code, ct))
            throw DomainException.Conflict("TENANT_CODE_EXISTS", "Šifra firme već postoji — izaberite drugu.");
        if (await db.Tenants.AsNoTracking().AnyAsync(t => t.TaxIdJib == jib, ct))
            throw DomainException.Conflict("TENANT_JIB_EXISTS", "Firma sa ovim JIB-om već postoji u registru.");

        var tenant = new Tenant
        {
            Code = code,
            Name = name,
            TaxIdJib = jib,
            Jurisdiction = request.Jurisdiction,
            Currency = currency,
            Address = request.Address?.Trim(),
            City = request.City?.Trim(),
            InternalNotes = request.InternalNotes?.Trim(),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Tenants.Add(tenant);

        if (!isGlobal && currentUser.UserId.HasValue)
        {
            db.UserTenantAccesses.Add(new UserTenantAccess
            {
                UserId = currentUser.UserId.Value,
                TenantId = tenant.Id,
                AccessLevel = TenantAccessLevel.Full,
                AssignedAt = DateTimeOffset.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("Tenant", tenant.Id.ToString(), "Created", tenant.Id,
            changes: new { tenant.Code, tenant.Name, tenant.TaxIdJib, tenant.Jurisdiction }, ct: ct);

        return ToDto(tenant);
    }

    public async Task<TenantDto> UpdateAsync(Guid id, UpdateTenantRequest request, CancellationToken ct = default)
    {
        await scopeService.RequireTenantWriteAccessAsync(id, ct);

        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw DomainException.NotFound("TENANT_NOT_FOUND", "Firma nije pronađena.");

        var name = request.Name?.Trim() ?? string.Empty;
        var currency = string.IsNullOrWhiteSpace(request.Currency) ? "BAM" : request.Currency.Trim().ToUpperInvariant();
        if (name.Length is < 2 or > 250)
            throw DomainException.Validation("TENANT_NAME_INVALID", "Naziv firme mora imati između 2 i 250 znakova.");
        if (currency.Length != 3)
            throw DomainException.Validation("TENANT_CURRENCY_INVALID", "Valuta mora biti troslovna ISO oznaka.");

        tenant.Name = name;
        tenant.Jurisdiction = request.Jurisdiction;
        tenant.Currency = currency;
        tenant.Address = request.Address?.Trim();
        tenant.City = request.City?.Trim();
        tenant.IsActive = request.IsActive;
        tenant.InternalNotes = request.InternalNotes?.Trim();

        await db.SaveChangesAsync(ct);
        await audit.LogAsync("Tenant", tenant.Id.ToString(), "Updated", tenant.Id,
            changes: new { tenant.Name, tenant.Jurisdiction, tenant.Currency, tenant.IsActive }, ct: ct);

        return ToDto(tenant);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw DomainException.NotFound("TENANT_NOT_FOUND", "Firma nije pronađena.");

        db.Tenants.Remove(tenant);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("Tenant", id.ToString(), "Deleted", id,
            changes: new { tenant.Code, tenant.Name }, ct: ct);
    }

    private static TenantDto ToDto(Tenant t) => new(
        t.Id, t.Code, t.Name, t.TaxIdJib, t.Jurisdiction, t.Currency,
        t.Address, t.City, t.IsActive, t.InternalNotes, t.CreatedAt);
}
