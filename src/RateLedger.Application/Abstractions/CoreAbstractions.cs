using RateLedger.Domain.Entities;

namespace RateLedger.Application.Abstractions;

public interface ITenantScopeService
{
    bool HasGlobalTenantAccess();
    Task<Tenant> RequireTenantReadAccessAsync(Guid tenantId, CancellationToken ct = default);
    Task<Tenant> RequireTenantWriteAccessAsync(Guid tenantId, CancellationToken ct = default);
    IQueryable<Tenant> ApplyTenantReadFilter(IQueryable<Tenant> query);
}

public interface IAuditService
{
    Task LogAsync(
        string entityType,
        string entityId,
        string action,
        Guid? tenantId = null,
        string? reason = null,
        object? changes = null,
        CancellationToken ct = default);
}

public interface IEmailSenderService
{
    bool IsConfigured { get; }
    string PublicBaseUrl { get; }
    Task SendAsync(string toEmail, string subject, string htmlBody, string plainTextBody, CancellationToken ct = default);
}
