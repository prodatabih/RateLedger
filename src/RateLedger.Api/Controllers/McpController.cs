using Microsoft.AspNetCore.Mvc;
using RateLedger.Api.Mcp;
using RateLedger.Application.Services;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Controllers;

public sealed record CreateMcpTokenRequest(string Name);

[ApiController]
[Route("api/v1/mcp")]
public sealed class McpController(
    McpTokenService tokens,
    McpToolCatalogService catalog) : ControllerBase
{
    [HttpGet("tokens")]
    [HasPermission(Permissions.McpUse)]
    [NoMcp("Upravljanje ličnim MCP tokenima vrši se isključivo kroz web aplikaciju.")]
    public async Task<ActionResult<IReadOnlyList<McpTokenDto>>> ListTokens(CancellationToken ct) =>
        Ok(await tokens.ListMyTokensAsync(ct));

    [HttpPost("tokens")]
    [HasPermission(Permissions.McpUse)]
    [NoMcp("Chat sam sebi ne smije otvarati nove pristupne tokene.")]
    public async Task<ActionResult<CreatedMcpTokenDto>> CreateToken([FromBody] CreateMcpTokenRequest request, CancellationToken ct) =>
        Created(string.Empty, await tokens.CreateTokenAsync(request.Name, ct));

    [HttpDelete("tokens/{tokenId:guid}")]
    [HasPermission(Permissions.McpUse)]
    [NoMcp("Opoziv MCP tokena vrši se direktno u web aplikaciji.")]
    public async Task<IActionResult> RevokeToken(Guid tokenId, CancellationToken ct)
    {
        var canManageAny = User.HasClaim(Permissions.ClaimType, Permissions.UsersAllManage);
        await tokens.RevokeTokenAsync(tokenId, allowAnyUser: canManageAny, ct);
        return NoContent();
    }

    [HttpGet("tools")]
    [HasPermission(Permissions.McpUse)]
    [NoMcp("MCP protokol već ima nativnu metodu tools/list za pregled dostupnih alata.")]
    public async Task<ActionResult<IReadOnlyList<AvailableMcpToolDto>>> ListAvailableTools() =>
        Ok(await catalog.GetAvailableForUserAsync(User));
}
