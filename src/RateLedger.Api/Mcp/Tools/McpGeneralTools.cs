using System.ComponentModel;
using ModelContextProtocol.Server;
using RateLedger.Application.Abstractions;

namespace RateLedger.Api.Mcp.Tools;

[McpServerToolType]
public sealed class McpGeneralTools(McpToolRunner runner, ICurrentUser currentUser)
{
    [McpOwn("Identitet prijavljenog korisnika, njegova prava i današnji datum za chat klijente.")]
    [McpServerTool(Name = "ko_sam_ja", ReadOnly = true, Title = "Ko sam ja")]
    [Description("Vraća podatke o prijavljenom korisniku, današnji datum i popis permisija u aplikaciji RateLedger.")]
    public Task<string> KoSamJa(CancellationToken ct = default) =>
        runner.RunAsync("ko_sam_ja", null, () => Task.FromResult<object>(new
        {
            danasnjiDatum = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
            korisnik = currentUser.FullName,
            email = currentUser.Email,
            permisije = currentUser.Permissions.OrderBy(p => p).ToList()
        }), ct);
}
