using System.ComponentModel;
using ModelContextProtocol.Server;
using RateLedger.Api.Controllers;
using RateLedger.Application.Services;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Mcp.Tools;

[McpServerToolType]
public sealed class McpLoanTools(McpToolRunner runner, LoanPlanService loans)
{
    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.List))]
    [HasPermission(Permissions.LoansAssignedRead)]
    [McpServerTool(Name = "kreditni_planovi", ReadOnly = true, Title = "Kreditni planovi")]
    [Description("Vraća sačuvane ponude banaka i kreditne planove za odabranu firmu sa izračunatim EKS-om i ratom.")]
    public Task<string> KreditniPlanovi(
        [Description("Id firme.")] Guid firmaId,
        [Description("Opciona pretraga po nazivu ponude ili banke.")] string? pretraga = null,
        CancellationToken ct = default) =>
        runner.RunAsync("kreditni_planovi", new { firmaId, pretraga }, () => loans.ListAsync(firmaId, pretraga, ct), ct);

    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.GetDetail))]
    [HasPermission(Permissions.LoansAssignedRead)]
    [McpServerTool(Name = "detalji_kredita", ReadOnly = true, Title = "Detalji kredita")]
    [Description("Vraća kompletan otplatni plan, izračunati EKS, godišnju rekapitulaciju i stres-test za sačuvani kredit.")]
    public Task<string> DetaljiKredita(
        [Description("Id firme.")] Guid firmaId,
        [Description("Id kreditnog plana.")] Guid planId,
        CancellationToken ct = default) =>
        runner.RunAsync("detalji_kredita", new { firmaId, planId }, () => loans.GetDetailAsync(firmaId, planId, ct), ct);

    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.Simulate))]
    [HasPermission(Permissions.LoansAssignedRead)]
    [McpServerTool(Name = "simuliraj_kredit", ReadOnly = false, Title = "Simuliraj kredit")]
    [Description("Radi brzu determinističku simulaciju kredita bez snimanja (NKS, EKS, troškovi obrade, rata, stres-test).")]
    public Task<string> SimulirajKredit(
        [Description("Id firme.")] Guid firmaId,
        [Description("Iznos kredita (glavnica).")] decimal glavnica,
        [Description("Rok otplate u mjesecima.")] int rokMjeseci,
        [Description("Nominalna godišnja kamatna stopa (NKS u %).")] decimal nksPct,
        [Description("Naknada za obradu kredita u % (npr. 1.0).")] decimal obradaPct = 0m,
        [Description("Fiksna naknada za obradu.")] decimal obradaFiksno = 0m,
        [Description("Mjesečna naknada za vođenje računa.")] decimal mjesecnaNaknada = 0m,
        [Description("Jednokratni dodatni troškovi (mjenice, procjena, hipoteka).")] decimal jednokratniTroskovi = 0m,
        [Description("EKS koji navodi banka (opciono za poređenje).")] decimal? bankinEksPct = null,
        [Description("Tip otplate: Annuity ili Linear.")] LoanRepaymentType tipOtplate = LoanRepaymentType.Annuity,
        [Description("Valuta (npr. BAM).")] string valuta = "BAM",
        CancellationToken ct = default) =>
        runner.RunAsync("simuliraj_kredit", new { firmaId, glavnica, rokMjeseci, nksPct, obradaPct, mjesecnaNaknada },
            () => loans.SimulateAsync(firmaId, new SaveLoanPlanRequest(
                "Simulacija", "Ponuda banke", valuta, DateOnly.FromDateTime(DateTime.UtcNow), null,
                glavnica, rokMjeseci, nksPct, bankinEksPct, tipOtplate, obradaPct, obradaFiksno,
                LoanFeeHandling.DeductedUpfront, mjesecnaNaknada, jednokratniTroskovi), ct), ct);

    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.ReverseSolve))]
    [HasPermission(Permissions.LoansAssignedRead)]
    [McpServerTool(Name = "izracunaj_nks_iz_eks", ReadOnly = false, Title = "Obrnuti izračun iz EKS-a ili rate")]
    [Description("Iz zadanog EKS-a (FROM_EKS) ili mjesečne rate (FROM_INSTALLMENT) i troškova obrade pronalazi tačnu nominalnu kamatnu stopu (NKS).")]
    public Task<string> IzracunajNksIzEks(
        [Description("Id firme.")] Guid firmaId,
        [Description("Mod: FROM_EKS ili FROM_INSTALLMENT.")] string mod,
        [Description("Ciljana vrijednost (EKS u % ili mjesečna rata u valuti).")] decimal ciljanaVrijednost,
        [Description("Iznos kredita (glavnica).")] decimal glavnica,
        [Description("Rok otplate u mjesecima.")] int rokMjeseci,
        [Description("Naknada za obradu u %.")] decimal obradaPct = 0m,
        [Description("Mjesečna naknada za vođenje.")] decimal mjesecnaNaknada = 0m,
        [Description("Jednokratni troškovi.")] decimal jednokratniTroskovi = 0m,
        [Description("Valuta.")] string valuta = "BAM",
        CancellationToken ct = default) =>
        runner.RunAsync("izracunaj_nks_iz_eks", new { firmaId, mod, ciljanaVrijednost, glavnica, rokMjeseci },
            () => loans.ReverseSolveAsync(firmaId, new ReverseSolveRequest(
                mod, ciljanaVrijednost, new SaveLoanPlanRequest(
                    "Obrnuti izračun", "Ponuda banke", valuta, DateOnly.FromDateTime(DateTime.UtcNow), null,
                    glavnica, rokMjeseci, 5m, null, LoanRepaymentType.Annuity, obradaPct, 0m,
                    LoanFeeHandling.DeductedUpfront, mjesecnaNaknada, jednokratniTroskovi)), ct), ct);

    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.Compare))]
    [HasPermission(Permissions.LoansAssignedRead)]
    [McpServerTool(Name = "uporedi_ponude_kredita", ReadOnly = true, Title = "Uporedi ponude kredita")]
    [Description("Upoređuje sačuvane ponude banaka za firmu po EKS-u, mjesečnoj rati i ukupnom trošku kredita te izdvaja najpovoljniju.")]
    public Task<string> UporediPonude(
        [Description("Id firme.")] Guid firmaId,
        CancellationToken ct = default) =>
        runner.RunAsync("uporedi_ponude_kredita", new { firmaId }, () => loans.CompareAsync(firmaId, [], ct), ct);

    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.Create))]
    [HasPermission(Permissions.LoansAssignedWrite)]
    [McpServerTool(Name = "sacuvaj_kreditni_plan", ReadOnly = false, Title = "Sačuvaj kreditni plan")]
    [Description("Kreira i snima kreditni plan / ponudu banke. Prije poziva pokaži korisniku parametre ponude i traži izričitu potvrdu.")]
    public Task<string> SacuvajKreditniPlan(
        [Description("Id firme.")] Guid firmaId,
        [Description("Naziv ponude.")] string naziv,
        [Description("Naziv banke.")] string banka,
        [Description("Iznos kredita.")] decimal glavnica,
        [Description("Rok otplate u mjesecima.")] int rokMjeseci,
        [Description("Nominalna stopa NKS u %.")] decimal nksPct,
        [Description("Naknada obrade u %.")] decimal obradaPct = 0m,
        [Description("Mjesečna naknada.")] decimal mjesecnaNaknada = 0m,
        [Description("Jednokratni troškovi.")] decimal jednokratniTroskovi = 0m,
        [Description("Bankin EKS u % (opciono).")] decimal? bankinEksPct = null,
        [Description("Valuta.")] string valuta = "BAM",
        CancellationToken ct = default) =>
        runner.RunAsync("sacuvaj_kreditni_plan", new { firmaId, naziv, banka, glavnica, rokMjeseci, nksPct },
            () => loans.CreateAsync(firmaId, new SaveLoanPlanRequest(
                naziv, banka, valuta, DateOnly.FromDateTime(DateTime.UtcNow), null,
                glavnica, rokMjeseci, nksPct, bankinEksPct, LoanRepaymentType.Annuity, obradaPct, 0m,
                LoanFeeHandling.DeductedUpfront, mjesecnaNaknada, jednokratniTroskovi), ct), ct);

    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.Update))]
    [HasPermission(Permissions.LoansAssignedWrite)]
    [McpServerTool(Name = "izmijeni_kreditni_plan", ReadOnly = false, Title = "Izmijeni kreditni plan")]
    [Description("Ažurira postojeći kreditni plan. Prije poziva pokaži korisniku izmjene i traži izričitu potvrdu.")]
    public Task<string> IzmijeniKreditniPlan(
        [Description("Id firme.")] Guid firmaId,
        [Description("Id kreditnog plana.")] Guid planId,
        [Description("Naziv ponude.")] string naziv,
        [Description("Naziv banke.")] string banka,
        [Description("Iznos kredita.")] decimal glavnica,
        [Description("Rok otplate u mjesecima.")] int rokMjeseci,
        [Description("Nominalna stopa NKS u %.")] decimal nksPct,
        [Description("Naknada obrade u %.")] decimal obradaPct = 0m,
        [Description("Mjesečna naknada.")] decimal mjesecnaNaknada = 0m,
        [Description("Jednokratni troškovi.")] decimal jednokratniTroskovi = 0m,
        [Description("Bankin EKS u % (opciono).")] decimal? bankinEksPct = null,
        [Description("Valuta.")] string valuta = "BAM",
        CancellationToken ct = default) =>
        runner.RunAsync("izmijeni_kreditni_plan", new { firmaId, planId, naziv, banka, glavnica, rokMjeseci, nksPct },
            () => loans.UpdateAsync(firmaId, planId, new SaveLoanPlanRequest(
                naziv, banka, valuta, DateOnly.FromDateTime(DateTime.UtcNow), null,
                glavnica, rokMjeseci, nksPct, bankinEksPct, LoanRepaymentType.Annuity, obradaPct, 0m,
                LoanFeeHandling.DeductedUpfront, mjesecnaNaknada, jednokratniTroskovi), ct), ct);

    [McpMirrors(typeof(LoanPlansController), nameof(LoanPlansController.Delete))]
    [HasPermission(Permissions.LoansAssignedWrite)]
    [McpServerTool(Name = "obrisi_kreditni_plan", ReadOnly = false, Destructive = true, Title = "Obriši kreditni plan")]
    [Description("Trajno briše kreditni plan. Prije poziva pokaži korisniku šta se briše i traži izričitu potvrdu.")]
    public Task<string> ObrisiKreditniPlan([Description("Id firme.")] Guid firmaId, [Description("Id plana.")] Guid planId, CancellationToken ct = default) =>
        runner.RunAsync("obrisi_kreditni_plan", new { firmaId, planId }, async () =>
        {
            await loans.DeleteAsync(firmaId, planId, ct);
            return new { obrisano = true, planId };
        }, ct);
}
