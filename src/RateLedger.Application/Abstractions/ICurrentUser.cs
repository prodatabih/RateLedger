namespace RateLedger.Application.Abstractions;

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Email { get; }
    string? FullName { get; }
    bool IsAuthenticated { get; }
    bool MustChangePassword { get; }
    bool IsLinkedToProfile { get; }
    IReadOnlySet<string> Permissions { get; }
    IReadOnlySet<Guid> AllowedTenantIds { get; }
    Guid? McpTokenId { get; }
    string? McpTokenName { get; }
    string CorrelationId { get; }

    bool HasPermission(string permission);
    bool HasAnyPermission(params string[] permissions);
}
