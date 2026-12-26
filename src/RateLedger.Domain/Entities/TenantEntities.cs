namespace RateLedger.Domain.Entities;

public enum Jurisdiction
{
    FBiH = 1,
    RS = 2,
    BrckoDistrikt = 3
}

public enum TenantAccessLevel
{
    ReadOnly = 1,
    Full = 2
}

/// <summary>
/// Firma / klijent (tenant) čiji se kamatni listovi i kreditni planovi vode odvojeno putem PostgreSQL RLS-a.
/// </summary>
public sealed class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string TaxIdJib { get; set; } = string.Empty;
    public Jurisdiction Jurisdiction { get; set; } = Jurisdiction.FBiH;
    public string Currency { get; set; } = "BAM";
    public string? Address { get; set; }
    public string? City { get; set; }
    public bool IsActive { get; set; } = true;
    public string? InternalNotes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<UserTenantAccess> UserAccesses { get; set; } = new List<UserTenantAccess>();
}

/// <summary>
/// Dodjela pristupa korisnika konkretnoj firmi.
/// </summary>
public sealed class UserTenantAccess
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public TenantAccessLevel AccessLevel { get; set; } = TenantAccessLevel.Full;
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
}
