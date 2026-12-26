using Microsoft.AspNetCore.Mvc;
using RateLedger.Application.Services;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Controllers;

[ApiController]
[Route("api/v1/audit")]
public sealed class AuditController(AuditQueryService auditQuery) : ControllerBase
{
    [HttpGet("logs")]
    [HasPermission(Permissions.AuditAllRead)]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> ListLogs(
        [FromQuery] Guid? tenantId,
        [FromQuery] string? entityType,
        [FromQuery] int limit = 200,
        CancellationToken ct = default) =>
        Ok(await auditQuery.ListAuditLogsAsync(tenantId, entityType, limit, ct));

    [HttpGet("mcp-calls")]
    [HasPermission(Permissions.AuditAllRead)]
    public async Task<ActionResult<IReadOnlyList<McpCallDto>>> ListMcpCalls(
        [FromQuery] string? toolName,
        [FromQuery] string? userEmail,
        [FromQuery] int limit = 200,
        CancellationToken ct = default) =>
        Ok(await auditQuery.ListMcpCallsAsync(toolName, userEmail, limit, ct));
}
