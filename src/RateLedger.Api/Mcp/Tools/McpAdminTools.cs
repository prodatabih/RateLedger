using System.ComponentModel;
using ModelContextProtocol.Server;
using RateLedger.Api.Controllers;
using RateLedger.Application.Abstractions;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Mcp.Tools;

[McpServerToolType]
public sealed class McpAdminTools(McpToolRunner runner, IAdminService admin)
{
    [McpMirrors(typeof(AdminController), nameof(AdminController.ListUsers))]
    [HasPermission(Permissions.UsersAllManage)]
    [McpServerTool(Name = "korisnici", ReadOnly = true, Title = "Korisnici")]
    [Description("Vraća listu korisnika aplikacije sa njihovim ulogama i dodijeljenim firmama.")]
    public Task<string> Korisnici(CancellationToken ct = default) =>
        runner.RunAsync("korisnici", null, () => admin.ListUsersAsync(ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.SetUserActive))]
    [HasPermission(Permissions.UsersAllManage)]
    [McpServerTool(Name = "postavi_aktivnost_korisnika", ReadOnly = false, Title = "Aktiviraj / deaktiviraj korisnika")]
    [Description("Aktivira ili deaktivira korisnički nalog. Prije poziva pokaži promjenu i traži izričitu potvrdu.")]
    public Task<string> PostaviAktivnost([Description("Id korisnika.")] Guid korisnikId, [Description("Aktivan (true/false).")] bool aktivan, CancellationToken ct = default) =>
        runner.RunAsync("postavi_aktivnost_korisnika", new { korisnikId, aktivan }, () => admin.SetUserActiveAsync(korisnikId, aktivan, ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.SetUserMaxTenants))]
    [HasPermission(Permissions.UsersAllManage)]
    [McpServerTool(Name = "postavi_kvotu_firmi", ReadOnly = false, Title = "Postavi kvotu firmi")]
    [Description("Postavlja maksimalan broj firmi koje korisnik smije kreirati. Prije poziva pokaži staro i novo stanje i traži izričitu potvrdu.")]
    public Task<string> PostaviKvotuFirmi([Description("Id korisnika.")] Guid korisnikId, [Description("Maksimalan broj firmi (1–500).")] int maxFirmi, CancellationToken ct = default) =>
        runner.RunAsync("postavi_kvotu_firmi", new { korisnikId, maxFirmi }, () => admin.SetUserMaxTenantsAsync(korisnikId, maxFirmi, ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.UpdateUserRoles))]
    [HasPermission(Permissions.UsersAllManage)]
    [McpServerTool(Name = "izmijeni_uloge_korisnika", ReadOnly = false, Title = "Izmijeni uloge korisnika")]
    [Description("Postavlja uloge korisnika. Prije poziva pokaži stare i nove uloge i traži izričitu potvrdu.")]
    public Task<string> IzmijeniUloge([Description("Id korisnika.")] Guid korisnikId, [Description("Nazivi uloga.")] string[] uloge, CancellationToken ct = default) =>
        runner.RunAsync("izmijeni_uloge_korisnika", new { korisnikId, uloge }, () => admin.UpdateUserRolesAndOverridesAsync(korisnikId, new UpdateUserRolesRequest(uloge), ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.AssignTenant))]
    [HasPermission(Permissions.UsersAllManage)]
    [McpServerTool(Name = "dodijeli_firmu_korisniku", ReadOnly = false, Title = "Dodijeli firmu korisniku")]
    [Description("Dodjeljuje pristup firmi korisniku. Prije poziva pokaži podatke i traži izričitu potvrdu.")]
    public Task<string> DodijeliFirmu([Description("Id korisnika.")] Guid korisnikId, [Description("Id firme.")] Guid firmaId, [Description("Nivo pristupa: Full ili ReadOnly.")] TenantAccessLevel nivo = TenantAccessLevel.Full, CancellationToken ct = default) =>
        runner.RunAsync("dodijeli_firmu_korisniku", new { korisnikId, firmaId, nivo }, () => admin.AssignTenantAccessAsync(korisnikId, new AssignTenantAccessRequest(firmaId, nivo), ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.RemoveTenant))]
    [HasPermission(Permissions.UsersAllManage)]
    [McpServerTool(Name = "ukloni_firmu_korisniku", ReadOnly = false, Destructive = true, Title = "Ukloni firmu korisniku")]
    [Description("Uklanja pristup korisnika konkretnoj firmi. Prije poziva pokaži korisniku šta se uklanja i traži izričitu potvrdu.")]
    public Task<string> UkloniFirmu([Description("Id korisnika.")] Guid korisnikId, [Description("Id firme.")] Guid firmaId, CancellationToken ct = default) =>
        runner.RunAsync("ukloni_firmu_korisniku", new { korisnikId, firmaId }, () => admin.RemoveTenantAccessAsync(korisnikId, firmaId, ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.ListRoles))]
    [HasAnyPermission(Permissions.RolesAllManage, Permissions.UsersAllManage)]
    [McpServerTool(Name = "uloge", ReadOnly = true, Title = "Uloge")]
    [Description("Vraća popis uloga i njihovih permisija.")]
    public Task<string> Uloge(CancellationToken ct = default) =>
        runner.RunAsync("uloge", null, () => admin.ListRolesAsync(ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.CreateRole))]
    [HasPermission(Permissions.RolesAllManage)]
    [McpServerTool(Name = "kreiraj_ulogu", ReadOnly = false, Title = "Kreiraj ulogu")]
    [Description("Kreira novu korisničku ulogu sa skupom permisija. Prije poziva pokaži podatke i traži izričitu potvrdu.")]
    public Task<string> KreirajUlogu([Description("Naziv uloge.")] string naziv, [Description("Opis.")] string opis, [Description("Lista permisija.")] string[] permisije, CancellationToken ct = default) =>
        runner.RunAsync("kreiraj_ulogu", new { naziv, opis, permisije }, () => admin.CreateRoleAsync(new CreateOrUpdateRoleRequest(naziv, opis, permisije), ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.UpdateRole))]
    [HasPermission(Permissions.RolesAllManage)]
    [McpServerTool(Name = "izmijeni_ulogu", ReadOnly = false, Title = "Izmijeni ulogu")]
    [Description("Mijenja postojeću ulogu i njene permisije. Prije poziva pokaži izmjene i traži izričitu potvrdu.")]
    public Task<string> IzmijeniUlogu([Description("Id uloge.")] Guid ulogaId, [Description("Naziv.")] string naziv, [Description("Opis.")] string opis, [Description("Lista permisija.")] string[] permisije, CancellationToken ct = default) =>
        runner.RunAsync("izmijeni_ulogu", new { ulogaId, naziv, permisije }, () => admin.UpdateRoleAsync(ulogaId, new CreateOrUpdateRoleRequest(naziv, opis, permisije), ct), ct);

    [McpMirrors(typeof(AdminController), nameof(AdminController.DeleteRole))]
    [HasPermission(Permissions.RolesAllManage)]
    [McpServerTool(Name = "obrisi_ulogu", ReadOnly = false, Destructive = true, Title = "Obriši ulogu")]
    [Description("Briše nesistemsku ulogu. Prije poziva pokaži koja uloga se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiUlogu([Description("Id uloge.")] Guid ulogaId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_ulogu", new { ulogaId }, async () =>
        {
            await admin.DeleteRoleAsync(ulogaId, ct);
            return new { obrisano = true, ulogaId };
        }, ct);
}
