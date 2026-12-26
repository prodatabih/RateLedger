using System.Collections.Frozen;

namespace RateLedger.Domain.Security;

/// <summary>
/// Jedini registar svih permisija u aplikaciji (oblik: oblast.opseg.radnja).
/// Identična lista stoji u RateLedger.Web/src/lib/permissions.ts.
/// </summary>
public static class Permissions
{
    public const string ClaimType = "perm";

    // Firme / tenanti
    public const string TenantsAssignedRead = "tenants.assigned.read";
    public const string TenantsAllRead = "tenants.all.read";
    public const string TenantsAssignedWrite = "tenants.assigned.write";
    public const string TenantsAllWrite = "tenants.all.write";

    // Kamatne stope (zakonske FBiH / RS / BD)
    public const string RatesAllRead = "rates.all.read";
    public const string RatesAllWrite = "rates.all.write";

    // Kamatni listovi (obračuni zateznih i ugovornih kamata)
    public const string InterestAssignedRead = "interest.assigned.read";
    public const string InterestAssignedWrite = "interest.assigned.write";
    public const string InterestAssignedExport = "interest.assigned.export";

    // Planer kredita (kreditne ponude, EKS, otplatni planovi)
    public const string LoansAssignedRead = "loans.assigned.read";
    public const string LoansAssignedWrite = "loans.assigned.write";
    public const string LoansAssignedExport = "loans.assigned.export";

    // Korisnici, uloge i revizija
    public const string UsersAllManage = "users.all.manage";
    public const string RolesAllManage = "roles.all.manage";
    public const string AuditAllRead = "audit.all.read";

    // MCP pristup iz chata
    public const string McpUse = "mcp.use";

    public static readonly IReadOnlyList<string> All =
    [
        TenantsAssignedRead,
        TenantsAllRead,
        TenantsAssignedWrite,
        TenantsAllWrite,
        RatesAllRead,
        RatesAllWrite,
        InterestAssignedRead,
        InterestAssignedWrite,
        InterestAssignedExport,
        LoansAssignedRead,
        LoansAssignedWrite,
        LoansAssignedExport,
        UsersAllManage,
        RolesAllManage,
        AuditAllRead,
        McpUse
    ];

    private static readonly FrozenSet<string> AllSet = All.ToFrozenSet(StringComparer.Ordinal);

    public static bool Exists(string? permission) =>
        !string.IsNullOrWhiteSpace(permission) && AllSet.Contains(permission);
}
