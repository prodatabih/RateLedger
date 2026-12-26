using RateLedger.Domain.Common;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Middleware;

public sealed class MustChangePasswordMiddleware(RequestDelegate next)
{
    private static readonly string[] AllowedPaths =
    [
        "/api/v1/auth/me",
        "/api/v1/auth/logout",
        "/api/v1/auth/change-password",
        "/api/v1/health",
        "/health"
    ];

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) &&
            context.User?.Identity?.IsAuthenticated == true)
        {
            var mustChange = string.Equals(
                context.User.FindFirst(AppUserClaimsPrincipalFactory.MustChangePasswordClaimType)?.Value,
                "true",
                StringComparison.OrdinalIgnoreCase);

            if (mustChange && !AllowedPaths.Any(p => path.Equals(p, StringComparison.OrdinalIgnoreCase)))
            {
                throw DomainException.Forbidden("PASSWORD_CHANGE_REQUIRED", "Prije nastavka rada morate promijeniti lozinku.");
            }
        }

        await next(context);
    }
}
