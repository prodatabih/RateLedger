using Microsoft.EntityFrameworkCore;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Common;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;

namespace RateLedger.Application.Services;

public sealed class TenantScopeService(IAppDbContext db, ICurrentUser currentUser) : ITenantScopeService
{
    public bool HasGlobalTenantAccess() =>
        currentUser.HasAnyPermission(Permissions.TenantsAllRead, Permissions.TenantsAllWrite);

    public IQueryable<Tenant> ApplyTenantReadFilter(IQueryable<Tenant> query)
    {
        if (HasGlobalTenantAccess()) return query;
        var allowed = currentUser.AllowedTenantIds;
        if (allowed.Count == 0) return query.Where(_ => false);
        return query.Where(t => allowed.Contains(t.Id));
    }

    public async Task<Tenant> RequireTenantReadAccessAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, ct);
        if (tenant is null)
            throw DomainException.NotFound("TENANT_NOT_FOUND", "Firma nije pronađena.");

        if (HasGlobalTenantAccess())
            return tenant;

        if (!currentUser.AllowedTenantIds.Contains(tenantId))
            throw DomainException.NotFound("TENANT_NOT_FOUND", "Firma nije pronađena.");

        return tenant;
    }

    public async Task<Tenant> RequireTenantWriteAccessAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await RequireTenantReadAccessAsync(tenantId, ct);
        if (HasGlobalTenantAccess())
            return tenant;

        var userId = currentUser.UserId ?? throw DomainException.Forbidden();
        var access = await db.UserTenantAccesses
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == userId && a.TenantId == tenantId, ct);

        if (access is null)
            throw DomainException.NotFound("TENANT_NOT_FOUND", "Firma nije pronađena.");

        if (access.AccessLevel != TenantAccessLevel.Full)
            throw DomainException.Forbidden("TENANT_READ_ONLY", "Za ovu firmu imate samo pravo pregleda (read-only).");

        return tenant;
    }
}

public sealed record AuditLogDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string? UserEmail,
    Guid? TenantId,
    string EntityType,
    string EntityId,
    string Action,
    string? Reason,
    string? ChangesJson,
    string? CorrelationId);

public sealed record McpCallDto(
    Guid Id,
    DateTimeOffset CalledAt,
    string UserEmail,
    string? TokenName,
    string ToolName,
    string ArgumentsJson,
    int DurationMs,
    int RowCount,
    string Outcome,
    string? CorrelationId);

public sealed class AuditQueryService(IAppDbContext db)
{
    public async Task<IReadOnlyList<AuditLogDto>> ListAuditLogsAsync(
        Guid? tenantId = null,
        string? entityType = null,
        int limit = 200,
        CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.AuditLogs.AsNoTracking().AsQueryable();

        if (tenantId.HasValue) q = q.Where(x => x.TenantId == tenantId.Value);
        if (!string.IsNullOrWhiteSpace(entityType)) q = q.Where(x => x.EntityType == entityType.Trim());

        return await q
            .OrderByDescending(x => x.OccurredAt)
            .Take(limit)
            .Select(x => new AuditLogDto(
                x.Id, x.OccurredAt, x.UserEmail, x.TenantId, x.EntityType, x.EntityId,
                x.Action, x.Reason, x.ChangesJson, x.CorrelationId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<McpCallDto>> ListMcpCallsAsync(
        string? toolName = null,
        string? userEmail = null,
        int limit = 200,
        CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.McpCallLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(toolName)) q = q.Where(x => x.ToolName == toolName.Trim());
        if (!string.IsNullOrWhiteSpace(userEmail))
        {
            var em = userEmail.Trim().ToLowerInvariant();
            q = q.Where(x => x.UserEmail.ToLower().Contains(em));
        }

        return await q
            .OrderByDescending(x => x.CalledAt)
            .Take(limit)
            .Select(x => new McpCallDto(
                x.Id, x.CalledAt, x.UserEmail, x.TokenName, x.ToolName, x.ArgumentsJson,
                x.DurationMs, x.RowCount, x.Outcome, x.CorrelationId))
            .ToListAsync(ct);
    }
}
