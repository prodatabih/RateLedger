using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RateLedger.Api.Security;
using RateLedger.Application.Services;
using RateLedger.Domain.Entities;
using RateLedger.Infrastructure.Persistence;

namespace RateLedger.Api.Mcp;

public sealed class McpTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext db,
    UserManager<AppUser> userManager,
    IUserClaimsPrincipalFactory<AppUser> claimsFactory)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "McpToken";
    private const string GenericFailureMessage = "Neispravan ili istekao MCP token.";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
            return AuthenticateResult.Fail(GenericFailureMessage);

        var authHeader = headerValues.ToString();
        if (!authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.Fail(GenericFailureMessage);

        var plaintext = authHeader["Bearer ".Length..].Trim();
        if (string.IsNullOrEmpty(plaintext) || !plaintext.StartsWith(McpTokenService.TokenPrefixMarker, StringComparison.Ordinal))
            return AuthenticateResult.Fail(GenericFailureMessage);

        var hash = McpTokenService.ComputeSha256Hex(plaintext);
        var now = DateTimeOffset.UtcNow;

        var token = await db.McpTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, Context.RequestAborted);
        if (token is null || !token.IsActive(now))
            return AuthenticateResult.Fail(GenericFailureMessage);

        var user = await userManager.FindByIdAsync(token.UserId.ToString());
        if (user is null || !user.IsActive || !user.IsLinkedToProfile || user.MustChangePassword)
            return AuthenticateResult.Fail(GenericFailureMessage);

        if (await userManager.IsLockedOutAsync(user))
            return AuthenticateResult.Fail(GenericFailureMessage);

        var principal = await claimsFactory.CreateAsync(user);
        if (principal.Identity is ClaimsIdentity identity)
        {
            identity.AddClaim(new Claim(HttpCurrentUser.McpTokenIdClaimType, token.Id.ToString()));
            identity.AddClaim(new Claim(HttpCurrentUser.McpTokenNameClaimType, token.Name));
        }

        try
        {
            token.LastUsedAt = now;
            await db.SaveChangesAsync(Context.RequestAborted);
        }
        catch
        {
            // namjerno zanemareno
        }

        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers["WWW-Authenticate"] = "Bearer";
        return Task.CompletedTask;
    }
}
