using System.ComponentModel;
using System.Reflection;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;
using RateLedger.Api.Mcp.Tools;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Mcp;

public sealed record AvailableMcpToolDto(
    string Name,
    string Title,
    string Description,
    bool ReadOnly,
    bool Destructive);

public static class McpRegistration
{
    public const string McpPolicyName = "Mcp";
    public const string McpRateLimitPolicyName = "mcp";

    public static readonly IReadOnlyList<Type> RegisteredToolTypes =
    [
        typeof(McpGeneralTools),
        typeof(McpTenantTools),
        typeof(McpInterestTools),
        typeof(McpLoanTools),
        typeof(McpAdminTools),
        typeof(McpAuditTools)
    ];

    public const string ServerInstructions = """
        RateLedger (Kamate i krediti) vodi kamatne listove (obračun zakonskih i ugovornih zateznih kamata za FBiH, RS i Brčko distrikt na osnovu računa, uplata i troškova) i planer kredita (obračun mjesečnih rata, stvarnog EKS-a, troškova obrade, vanrednih uplata, obrnutog izračuna iz EKS-a i uporednog pregleda ponuda banaka).
        Odgovaraj na bosanskom (ijekavica).
        Zapise korisniku navodi nazivom i oznakom, a interne Id-eve ne prikazuj osim kad su potrebni za tehničku provjeru.
        Za današnji datum, prijavljenog korisnika i njegova prava pozovi alat ko_sam_ja.
        Nikada ne računaj kamate, rate ni EKS napamet — koristi isključivo determinističke rezultate alata.
        Kad alat odbije poziv zbog prava, ne pokušavaj zaobići drugim alatom.
        Liste su ograničene na najviše 500 redova — kad je rezultat skraćen, suzi filter.
        Prije SVAKOG alata koji upisuje, mijenja ili briše pokaži korisniku tačno šta se mijenja (staro i novo) i traži izričitu potvrdu. Bez potvrde ne pozivaj.
        """;

    public static IServiceCollection AddRateLedgerMcp(this IServiceCollection services)
    {
        services.AddScoped<McpToolRunner>();
        services.AddScoped<McpToolCatalogService>();

        services.AddAuthorizationBuilder()
            .AddPolicy(McpPolicyName, policy =>
            {
                policy.AddAuthenticationSchemes(McpTokenAuthenticationHandler.SchemeName);
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new PermissionRequirement([Permissions.McpUse]));
            });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(McpRateLimitPolicyName, httpContext =>
            {
                var tokenKey = httpContext.User.FindFirst("mcp_token_id")?.Value
                               ?? httpContext.Connection.RemoteIpAddress?.ToString()
                               ?? "anon";

                return RateLimitPartition.GetFixedWindowLimiter(tokenKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });
        });

        services.AddMcpServer(o =>
            {
                o.ServerInfo = new()
                {
                    Name = "rateledger",
                    Title = "RateLedger — Kamate i krediti",
                    Version = "1.0.0"
                };
                o.ServerInstructions = ServerInstructions;
            })
            .WithHttpTransport(o => o.Stateless = true)
            .AddAuthorizationFilters()
            .WithTools<McpGeneralTools>(McpOutput.Json)
            .WithTools<McpTenantTools>(McpOutput.Json)
            .WithTools<McpInterestTools>(McpOutput.Json)
            .WithTools<McpLoanTools>(McpOutput.Json)
            .WithTools<McpAdminTools>(McpOutput.Json)
            .WithTools<McpAuditTools>(McpOutput.Json);

        return services;
    }
}

public sealed class McpToolCatalogService(IAuthorizationService authorizationService)
{
    public async Task<IReadOnlyList<AvailableMcpToolDto>> GetAvailableForUserAsync(ClaimsPrincipal user)
    {
        var result = new List<AvailableMcpToolDto>();

        foreach (var toolType in McpRegistration.RegisteredToolTypes)
        {
            var classPolicies = ExtractPolicies(toolType);

            foreach (var method in toolType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var toolAttr = method.GetCustomAttribute<McpServerToolAttribute>();
                if (toolAttr is null) continue;

                var policies = classPolicies.Concat(ExtractPolicies(method)).ToList();
                var authorized = true;
                foreach (var policyName in policies)
                {
                    var authResult = await authorizationService.AuthorizeAsync(user, policyName);
                    if (!authResult.Succeeded)
                    {
                        authorized = false;
                        break;
                    }
                }
                if (!authorized) continue;

                var description = method.GetCustomAttribute<DescriptionAttribute>()?.Description ?? string.Empty;
                var isDestructive = !toolAttr.ReadOnly &&
                    method.GetCustomAttributes<McpMirrorsAttribute>().Any(m =>
                        m.ControllerType.GetMethod(m.ActionName)?.GetCustomAttribute<Microsoft.AspNetCore.Mvc.HttpDeleteAttribute>() is not null);

                result.Add(new AvailableMcpToolDto(
                    Name: toolAttr.Name ?? method.Name,
                    Title: toolAttr.Title ?? toolAttr.Name ?? method.Name,
                    Description: description,
                    ReadOnly: toolAttr.ReadOnly,
                    Destructive: isDestructive));
            }
        }

        return result.OrderBy(t => t.ReadOnly ? 0 : 1).ThenBy(t => t.Name).ToList();
    }

    private static IEnumerable<string> ExtractPolicies(MemberInfo member) =>
        member.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Select(a => a.Policy)
            .Where(p => !string.IsNullOrWhiteSpace(p))!;
}
