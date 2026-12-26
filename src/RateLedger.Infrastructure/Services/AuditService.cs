using System.Text.Json;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Entities;
using RateLedger.Infrastructure.Persistence;

namespace RateLedger.Infrastructure.Services;

public sealed class AuditService(AppDbContext db, ICurrentUser currentUser) : IAuditService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task LogAsync(
        string entityType,
        string entityId,
        string action,
        Guid? tenantId = null,
        string? reason = null,
        object? changes = null,
        CancellationToken ct = default)
    {
        var log = new AuditLog
        {
            OccurredAt = DateTimeOffset.UtcNow,
            UserId = currentUser.UserId,
            UserEmail = currentUser.Email,
            TenantId = tenantId,
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            Reason = reason,
            ChangesJson = changes is null ? null : JsonSerializer.Serialize(changes, JsonOptions),
            CorrelationId = currentUser.CorrelationId
        };

        db.AuditLogs.Add(log);
        await db.SaveChangesAsync(ct);
    }
}
