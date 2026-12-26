using System.ComponentModel;
using ModelContextProtocol.Server;
using RateLedger.Api.Controllers;
using RateLedger.Application.Services;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Mcp.Tools;

[McpServerToolType]
public sealed class McpInterestTools(
    McpToolRunner runner,
    InterestRateService rates,
    InterestCaseService cases)
{
    [McpMirrors(typeof(InterestRatesController), nameof(InterestRatesController.List))]
    [HasPermission(Permissions.RatesAllRead)]
    [McpServerTool(Name = "kamatne_stope", ReadOnly = true, Title = "Zakonske kamatne stope")]
    [Description("Vraća tabelu zakonskih stopa zatezne kamate za FBiH, RS i Brčko distrikt (godišnje stope u %).")]
    public Task<string> KamatneStope(
        [Description("Opcioni filter entiteta: FBiH, RS ili BrckoDistrikt.")] Jurisdiction? entitet = null,
        CancellationToken ct = default) =>
        runner.RunAsync("kamatne_stope", new { entitet }, () => rates.ListAsync(entitet, ct), ct);

    [McpMirrors(typeof(InterestRatesController), nameof(InterestRatesController.Create))]
    [HasPermission(Permissions.RatesAllWrite)]
    [McpServerTool(Name = "dodaj_kamatnu_stopu", ReadOnly = false, Title = "Dodaj kamatnu stopu")]
    [Description("Dodaje novi period zakonske kamatne stope. Prije poziva pokaži korisniku podatke i traži izričitu potvrdu.")]
    public Task<string> DodajKamatnuStopu(
        [Description("Entitet: FBiH, RS ili BrckoDistrikt.")] Jurisdiction entitet,
        [Description("Datum početka važenja (ISO yyyy-MM-dd).")] DateOnly vaziOd,
        [Description("Godišnja stopa u % (npr. 10.0).")] decimal godisnjaStopaPct,
        [Description("Pravni osnov / opis.")] string pravniOsnov,
        [Description("Opcioni datum kraja važenja (ISO yyyy-MM-dd).")] DateOnly? vaziDo = null,
        CancellationToken ct = default) =>
        runner.RunAsync("dodaj_kamatnu_stopu", new { entitet, vaziOd, vaziDo, godisnjaStopaPct, pravniOsnov },
            () => rates.CreateAsync(new UpsertInterestRateRequest(entitet, vaziOd, vaziDo, godisnjaStopaPct, pravniOsnov), ct), ct);

    [McpMirrors(typeof(InterestRatesController), nameof(InterestRatesController.Update))]
    [HasPermission(Permissions.RatesAllWrite)]
    [McpServerTool(Name = "izmijeni_kamatnu_stopu", ReadOnly = false, Title = "Izmijeni kamatnu stopu")]
    [Description("Mijenja postojeću stavku zakonske kamatne stope. Prije poziva pokaži izmjene i traži izričitu potvrdu.")]
    public Task<string> IzmijeniKamatnuStopu(
        [Description("Id stope.")] Guid stopaId,
        [Description("Entitet.")] Jurisdiction entitet,
        [Description("Važi od (ISO datum).")] DateOnly vaziOd,
        [Description("Godišnja stopa u %.")] decimal godisnjaStopaPct,
        [Description("Pravni osnov.")] string pravniOsnov,
        [Description("Opcioni datum do (ISO datum).")] DateOnly? vaziDo = null,
        CancellationToken ct = default) =>
        runner.RunAsync("izmijeni_kamatnu_stopu", new { stopaId, entitet, vaziOd, vaziDo, godisnjaStopaPct },
            () => rates.UpdateAsync(stopaId, new UpsertInterestRateRequest(entitet, vaziOd, vaziDo, godisnjaStopaPct, pravniOsnov), ct), ct);

    [McpMirrors(typeof(InterestRatesController), nameof(InterestRatesController.Delete))]
    [HasPermission(Permissions.RatesAllWrite)]
    [McpServerTool(Name = "obrisi_kamatnu_stopu", ReadOnly = false, Destructive = true, Title = "Obriši kamatnu stopu")]
    [Description("Briše stavku iz registra zakonskih kamatnih stopa. Prije poziva pokaži korisniku šta se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiKamatnuStopu([Description("Id stope.")] Guid stopaId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_kamatnu_stopu", new { stopaId }, async () =>
        {
            await rates.DeleteAsync(stopaId, ct);
            return new { obrisano = true, stopaId };
        }, ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.List))]
    [HasPermission(Permissions.InterestAssignedRead)]
    [McpServerTool(Name = "kamatni_listovi", ReadOnly = true, Title = "Kamatni listovi")]
    [Description("Vraća listu predmeta kamatnih listova za odabranu firmu (sa zbirom računa i uplata).")]
    public Task<string> KamatniListovi(
        [Description("Id firme.")] Guid firmaId,
        [Description("Opciona pretraga po oznaci, nazivu ili partneru.")] string? pretraga = null,
        CancellationToken ct = default) =>
        runner.RunAsync("kamatni_listovi", new { firmaId, pretraga }, () => cases.ListAsync(firmaId, pretraga, ct), ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.GetDetail))]
    [HasPermission(Permissions.InterestAssignedRead)]
    [McpServerTool(Name = "detalji_kamatnog_lista", ReadOnly = true, Title = "Detalji kamatnog lista")]
    [Description("Vraća račune, uplate, troškove i kompletan deterministički obračun kamatnog lista na zadani datum obračuna.")]
    public Task<string> DetaljiKamatnogLista(
        [Description("Id firme.")] Guid firmaId,
        [Description("Id kamatnog lista.")] Guid predmetId,
        [Description("Opcioni datum obračuna (ISO yyyy-MM-dd).")] DateOnly? datumObracuna = null,
        CancellationToken ct = default) =>
        runner.RunAsync("detalji_kamatnog_lista", new { firmaId, predmetId, datumObracuna },
            () => cases.GetDetailAsync(firmaId, predmetId, datumObracuna, ct), ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.Create))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "kreiraj_kamatni_list", ReadOnly = false, Title = "Kreiraj kamatni list")]
    [Description("Kreira novi predmet kamatnog lista za firmu. Prije poziva pokaži korisniku parametre i traži izričitu potvrdu.")]
    public Task<string> KreirajKamatniList(
        [Description("Id firme.")] Guid firmaId,
        [Description("Oznaka predmeta (npr. KL-2026-01).")] string oznaka,
        [Description("Naziv kamatnog lista.")] string naziv,
        [Description("Naziv dužnika / partnera.")] string partner,
        [Description("Datum obračuna (ISO yyyy-MM-dd).")] DateOnly datumObracuna,
        [Description("Režim stope: StatutoryFBiH, StatutoryRS, StatutoryBrcko ili ContractualFixed.")] InterestRateType rezimStope = InterestRateType.StatutoryFBiH,
        [Description("Ugovorna godišnja stopa u % (ako je ContractualFixed).")] decimal? ugovornaStopaPct = null,
        [Description("Metod: Proportional ili Conformal.")] InterestCalculationMethod metod = InterestCalculationMethod.Proportional,
        [Description("Konvencija dana: ActualActual, Actual365 ili Actual360.")] DayCountConvention brojDana = DayCountConvention.ActualActual,
        [Description("Redoslijed zatvaranja: PrincipalFirst, LegalZoo313 ili LinkedInvoiceThenFifo.")] PaymentAllocationOrder redoslijed = PaymentAllocationOrder.PrincipalFirst,
        [Description("Ograniči kamatu na iznos glavnice (čl. 3. Zakona FBiH).")] bool ograniciNaGlavnicu = true,
        [Description("Valuta (npr. BAM).")] string valuta = "BAM",
        CancellationToken ct = default) =>
        runner.RunAsync("kreiraj_kamatni_list", new { firmaId, oznaka, naziv, partner, datumObracuna, rezimStope },
            () => cases.CreateAsync(firmaId, new CreateOrUpdateInterestCaseRequest(
                oznaka, naziv, partner, null, null, valuta, datumObracuna, rezimStope, ugovornaStopaPct,
                metod, brojDana, redoslijed, ograniciNaGlavnicu, null), ct), ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.Update))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "izmijeni_kamatni_list", ReadOnly = false, Title = "Izmijeni kamatni list")]
    [Description("Mijenja parametre postojećeg kamatnog lista. Prije poziva pokaži korisniku staro i novo stanje i traži izričitu potvrdu.")]
    public Task<string> IzmijeniKamatniList(
        [Description("Id firme.")] Guid firmaId,
        [Description("Id kamatnog lista.")] Guid predmetId,
        [Description("Oznaka predmeta.")] string oznaka,
        [Description("Naziv.")] string naziv,
        [Description("Partner / dužnik.")] string partner,
        [Description("Datum obračuna (ISO).")] DateOnly datumObracuna,
        [Description("Režim stope.")] InterestRateType rezimStope = InterestRateType.StatutoryFBiH,
        [Description("Ugovorna stopa %.")] decimal? ugovornaStopaPct = null,
        [Description("Metod obračuna.")] InterestCalculationMethod metod = InterestCalculationMethod.Proportional,
        [Description("Konvencija dana.")] DayCountConvention brojDana = DayCountConvention.ActualActual,
        [Description("Redoslijed namirenja.")] PaymentAllocationOrder redoslijed = PaymentAllocationOrder.PrincipalFirst,
        [Description("Ograniči kamatu na glavnicu.")] bool ograniciNaGlavnicu = true,
        [Description("Valuta.")] string valuta = "BAM",
        CancellationToken ct = default) =>
        runner.RunAsync("izmijeni_kamatni_list", new { firmaId, predmetId, oznaka, datumObracuna },
            () => cases.UpdateAsync(firmaId, predmetId, new CreateOrUpdateInterestCaseRequest(
                oznaka, naziv, partner, null, null, valuta, datumObracuna, rezimStope, ugovornaStopaPct,
                metod, brojDana, redoslijed, ograniciNaGlavnicu, null), ct), ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.Delete))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "obrisi_kamatni_list", ReadOnly = false, Destructive = true, Title = "Obriši kamatni list")]
    [Description("Trajno briše kamatni list sa svim računima i uplatama. Prije poziva pokaži šta se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiKamatniList([Description("Id firme.")] Guid firmaId, [Description("Id predmeta.")] Guid predmetId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_kamatni_list", new { firmaId, predmetId }, async () =>
        {
            await cases.DeleteAsync(firmaId, predmetId, ct);
            return new { obrisano = true, predmetId };
        }, ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.AddInvoice))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "dodaj_racun_u_kamatni_list", ReadOnly = false, Title = "Dodaj račun")]
    [Description("Dodaje račun (glavnicu) u kamatni list. Prije poziva pokaži korisniku podatke računa i traži izričitu potvrdu.")]
    public Task<string> DodajRacun(
        [Description("Id firme.")] Guid firmaId,
        [Description("Id kamatnog lista.")] Guid predmetId,
        [Description("Broj računa.")] string brojRacuna,
        [Description("Datum izdavanja (ISO).")] DateOnly datumIzdavanja,
        [Description("Datum dospijeća (ISO).")] DateOnly datumDospijeca,
        [Description("Iznos računa.")] decimal iznos,
        [Description("Opcioni opis.")] string? opis = null,
        CancellationToken ct = default) =>
        runner.RunAsync("dodaj_racun_u_kamatni_list", new { firmaId, predmetId, brojRacuna, datumDospijeca, iznos },
            () => cases.AddInvoiceAsync(firmaId, predmetId, new UpsertInvoiceRequest(brojRacuna, datumIzdavanja, datumDospijeca, iznos, opis), ct), ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.DeleteInvoice))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "obrisi_racun_iz_kamatnog_lista", ReadOnly = false, Destructive = true, Title = "Obriši račun")]
    [Description("Briše račun iz kamatnog lista. Prije poziva pokaži koji račun se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiRacun([Description("Id firme.")] Guid firmaId, [Description("Id predmeta.")] Guid predmetId, [Description("Id računa.")] Guid racunId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_racun_iz_kamatnog_lista", new { firmaId, predmetId, racunId }, async () =>
        {
            await cases.DeleteInvoiceAsync(firmaId, predmetId, racunId, ct);
            return new { obrisano = true, racunId };
        }, ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.AddPayment))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "dodaj_uplatu_u_kamatni_list", ReadOnly = false, Title = "Dodaj uplatu")]
    [Description("Dodaje plaćanje/uplatu u kamatni list. Prije poziva pokaži podatke uplate i traži izričitu potvrdu.")]
    public Task<string> DodajUplatu(
        [Description("Id firme.")] Guid firmaId,
        [Description("Id kamatnog lista.")] Guid predmetId,
        [Description("Broj izvoda / referenca.")] string referenca,
        [Description("Datum uplate (ISO).")] DateOnly datumUplate,
        [Description("Iznos uplate.")] decimal iznos,
        [Description("Opcioni Id vezanog računa.")] Guid? vezaniRacunId = null,
        [Description("Opcioni opis.")] string? opis = null,
        CancellationToken ct = default) =>
        runner.RunAsync("dodaj_uplatu_u_kamatni_list", new { firmaId, predmetId, referenca, datumUplate, iznos },
            () => cases.AddPaymentAsync(firmaId, predmetId, new UpsertPaymentRequest(referenca, datumUplate, iznos, vezaniRacunId, opis), ct), ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.DeletePayment))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "obrisi_uplatu_iz_kamatnog_lista", ReadOnly = false, Destructive = true, Title = "Obriši uplatu")]
    [Description("Briše uplatu iz kamatnog lista. Prije poziva pokaži koja uplata se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiUplatu([Description("Id firme.")] Guid firmaId, [Description("Id predmeta.")] Guid predmetId, [Description("Id uplate.")] Guid uplataId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_uplatu_iz_kamatnog_lista", new { firmaId, predmetId, uplataId }, async () =>
        {
            await cases.DeletePaymentAsync(firmaId, predmetId, uplataId, ct);
            return new { obrisano = true, uplataId };
        }, ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.AddExpense))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "dodaj_trosak_u_kamatni_list", ReadOnly = false, Title = "Dodaj trošak")]
    [Description("Dodaje trošak opomene ili postupka u kamatni list. Prije poziva pokaži podatke i traži izričitu potvrdu.")]
    public Task<string> DodajTrosak(
        [Description("Id firme.")] Guid firmaId,
        [Description("Id kamatnog lista.")] Guid predmetId,
        [Description("Datum troška (ISO).")] DateOnly datumTroska,
        [Description("Iznos troška.")] decimal iznos,
        [Description("Opis troška.")] string opis,
        CancellationToken ct = default) =>
        runner.RunAsync("dodaj_trosak_u_kamatni_list", new { firmaId, predmetId, datumTroska, iznos, opis },
            () => cases.AddExpenseAsync(firmaId, predmetId, new UpsertExpenseRequest(datumTroska, iznos, opis), ct), ct);

    [McpMirrors(typeof(InterestCasesController), nameof(InterestCasesController.DeleteExpense))]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [McpServerTool(Name = "obrisi_trosak_iz_kamatnog_lista", ReadOnly = false, Destructive = true, Title = "Obriši trošak")]
    [Description("Briše trošak iz kamatnog lista. Prije poziva pokaži koji trošak se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiTrosak([Description("Id firme.")] Guid firmaId, [Description("Id predmeta.")] Guid predmetId, [Description("Id troška.")] Guid trosakId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_trosak_iz_kamatnog_lista", new { firmaId, predmetId, trosakId }, async () =>
        {
            await cases.DeleteExpenseAsync(firmaId, predmetId, trosakId, ct);
            return new { obrisano = true, trosakId };
        }, ct);
}
