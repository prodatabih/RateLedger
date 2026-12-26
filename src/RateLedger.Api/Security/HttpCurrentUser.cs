using System.Security.Claims;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Security;

public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public const string McpTokenIdClaimType = "mcp_token_id";
    public const string McpTokenNameClaimType = "mcp_token_name";

    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email);

    public string? FullName => Principal?.FindFirstValue(AppUserClaimsPrincipalFactory.FullNameClaimType);

    public bool MustChangePassword =>
        string.Equals(Principal?.FindFirstValue(AppUserClaimsPrincipalFactory.MustChangePasswordClaimType), "true", StringComparison.OrdinalIgnoreCase);

    public bool IsLinkedToProfile =>
        !string.Equals(Principal?.FindFirstValue(AppUserClaimsPrincipalFactory.IsLinkedClaimType), "false", StringComparison.OrdinalIgnoreCase);

    public IReadOnlySet<string> Permissions =>
        Principal?.FindAll(Domain.Security.Permissions.ClaimType)
            .Select(c => c.Value)
            .ToHashSet(StringComparer.Ordinal)
        ?? new HashSet<string>(StringComparer.Ordinal);

    public IReadOnlySet<Guid> AllowedTenantIds =>
        Principal?.FindAll(AppUserClaimsPrincipalFactory.AllowedTenantClaimType)
            .Select(c => Guid.TryParse(c.Value, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToHashSet()
        ?? new HashSet<Guid>();

    public Guid? McpTokenId =>
        Guid.TryParse(Principal?.FindFirstValue(McpTokenIdClaimType), out var id) ? id : null;

    public string? McpTokenName => Principal?.FindFirstValue(McpTokenNameClaimType);

    public string CorrelationId =>
        httpContextAccessor.HttpContext?.Items["CorrelationId"] as string
        ?? httpContextAccessor.HttpContext?.TraceIdentifier
        ?? Guid.NewGuid().ToString("N")[..12];

    public bool HasPermission(string permission) => Permissions.Contains(permission);
    public bool HasAnyPermission(params string[] permissions) => permissions.Any(Permissions.Contains);
}
