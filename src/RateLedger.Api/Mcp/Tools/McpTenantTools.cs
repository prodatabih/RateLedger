using System.ComponentModel;
using ModelContextProtocol.Server;
using RateLedger.Api.Controllers;
using RateLedger.Application.Services;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Mcp.Tools;

[McpServerToolType]
public sealed class McpTenantTools(McpToolRunner runner, TenantService tenants)
{
    [McpMirrors(typeof(TenantsController), nameof(TenantsController.List))]
    [HasAnyPermission(Permissions.TenantsAssignedRead, Permissions.TenantsAllRead)]
    [McpServerTool(Name = "firme", ReadOnly = true, Title = "Firme")]
    [Description("Vraća listu firmi kojima korisnik ima pristup. Opciono filtrira po nazivu, šifri ili JIB-u.")]
    public Task<string> Firme(
        [Description("Opcioni pojam za pretragu po nazivu, šifri ili JIB-u.")] string? pretraga = null,
        CancellationToken ct = default) =>
        runner.RunAsync("firme", new { pretraga }, () => tenants.ListAsync(pretraga, ct), ct);

    [McpMirrors(typeof(TenantsController), nameof(TenantsController.Get))]
    [HasAnyPermission(Permissions.TenantsAssignedRead, Permissions.TenantsAllRead)]
    [McpServerTool(Name = "detalji_firme", ReadOnly = true, Title = "Detalji firme")]
    [Description("Vraća detalje jedne firme po njenom Id-u.")]
    public Task<string> DetaljiFirme([Description("Id firme.")] Guid firmaId, CancellationToken ct = default) =>
        runner.RunAsync("detalji_firme", new { firmaId }, () => tenants.GetAsync(firmaId, ct), ct);

    [McpMirrors(typeof(TenantsController), nameof(TenantsController.Create))]
    [HasAnyPermission(Permissions.TenantsAssignedWrite, Permissions.TenantsAllWrite)]
    [McpServerTool(Name = "kreiraj_firmu", ReadOnly = false, Title = "Kreiraj firmu")]
    [Description("Kreira novu firmu u registru. Prije poziva pokaži korisniku podatke nove firme i traži izričitu potvrdu.")]
    public Task<string> KreirajFirmu(
        [Description("Jedinstvena šifra firme.")] string sifra,
        [Description("Pun naziv firme.")] string naziv,
        [Description("JIB (8–16 cifara).")] string jib,
        [Description("Entitet: FBiH, RS ili BrckoDistrikt.")] Jurisdiction entitet = Jurisdiction.FBiH,
        [Description("Troslovna valuta (npr. BAM, EUR).")] string valuta = "BAM",
        [Description("Adresa firme (opciono).")] string? adresa = null,
        [Description("Grad (opciono).")] string? grad = null,
        CancellationToken ct = default) =>
        runner.RunAsync("kreiraj_firmu", new { sifra, naziv, jib, entitet, valuta },
            () => tenants.CreateAsync(new CreateTenantRequest(sifra, naziv, jib, entitet, valuta, adresa, grad), ct), ct);

    [McpMirrors(typeof(TenantsController), nameof(TenantsController.Update))]
    [HasAnyPermission(Permissions.TenantsAssignedWrite, Permissions.TenantsAllWrite)]
    [McpServerTool(Name = "izmijeni_firmu", ReadOnly = false, Title = "Izmijeni firmu")]
    [Description("Mijenja osnovne podatke firme. Prije poziva pokaži korisniku staro i novo stanje i traži izričitu potvrdu.")]
    public Task<string> IzmijeniFirmu(
        [Description("Id firme.")] Guid firmaId,
        [Description("Novi naziv firme.")] string naziv,
        [Description("Entitet: FBiH, RS ili BrckoDistrikt.")] Jurisdiction entitet,
        [Description("Valuta (npr. BAM).")] string valuta = "BAM",
        [Description("Adresa (opciono).")] string? adresa = null,
        [Description("Grad (opciono).")] string? grad = null,
        [Description("Da li je firma aktivna.")] bool aktivna = true,
        CancellationToken ct = default) =>
        runner.RunAsync("izmijeni_firmu", new { firmaId, naziv, entitet, valuta, aktivna },
            () => tenants.UpdateAsync(firmaId, new UpdateTenantRequest(naziv, entitet, valuta, adresa, grad, aktivna, null), ct), ct);

    [McpMirrors(typeof(TenantsController), nameof(TenantsController.Delete))]
    [HasPermission(Permissions.TenantsAllWrite)]
    [McpServerTool(Name = "obrisi_firmu", ReadOnly = false, Destructive = true, Title = "Obriši firmu")]
    [Description("Trajno briše firmu i sve njene kamatne listove i kreditne planove. Prije poziva pokaži korisniku šta se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiFirmu([Description("Id firme.")] Guid firmaId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_firmu", new { firmaId }, async () =>
        {
            await tenants.DeleteAsync(firmaId, ct);
            return new { obrisano = true, firmaId };
        }, ct);
}
