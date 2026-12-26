using System.ComponentModel;
using ModelContextProtocol.Server;
using RateLedger.Api.Controllers;
using RateLedger.Application.Services;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Mcp.Tools;

[McpServerToolType]
public sealed class McpAuditTools(McpToolRunner runner, AuditQueryService auditQuery)
{
    [McpMirrors(typeof(AuditController), nameof(AuditController.ListLogs))]
    [HasPermission(Permissions.AuditAllRead)]
    [McpServerTool(Name = "revizijski_log", ReadOnly = true, Title = "Revizijski log")]
    [Description("Vraća revizijski log izmjena u aplikaciji (najviše 500 redova).")]
    public Task<string> RevizijskiLog(
        [Description("Opcioni Id firme.")] Guid? firmaId = null,
        [Description("Opcioni tip entiteta (npr. InterestCase, LoanPlan).")] string? entitet = null,
        [Description("Maksimalan broj redova (1–500).")] int limit = 100,
        CancellationToken ct = default) =>
        runner.RunAsync("revizijski_log", new { firmaId, entitet, limit }, () => auditQuery.ListAuditLogsAsync(firmaId, entitet, limit, ct), ct);

    [McpMirrors(typeof(AuditController), nameof(AuditController.ListMcpCalls))]
    [HasPermission(Permissions.AuditAllRead)]
    [McpServerTool(Name = "mcp_pozivi", ReadOnly = true, Title = "Log poziva iz chata")]
    [Description("Vraća log poziva MCP alata iz AI klijenata.")]
    public Task<string> McpPozivi(
        [Description("Opcioni naziv alata.")] string? alat = null,
        [Description("Opcioni e-mail korisnika.")] string? korisnikEmail = null,
        [Description("Maksimalan broj redova (1–500).")] int limit = 100,
        CancellationToken ct = default) =>
        runner.RunAsync("mcp_pozivi", new { alat, korisnikEmail, limit }, () => auditQuery.ListMcpCallsAsync(alat, korisnikEmail, limit, ct), ct);
}
