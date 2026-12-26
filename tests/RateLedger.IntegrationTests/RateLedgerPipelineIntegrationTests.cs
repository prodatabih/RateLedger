using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;
using RateLedger.Api.Controllers;
using RateLedger.Application.Engine;
using RateLedger.Application.Services;
using RateLedger.Domain.Entities;
using Xunit;

namespace RateLedger.IntegrationTests;

public sealed class RateLedgerPipelineIntegrationTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private string _dbName = string.Empty;
    private string _connStr = string.Empty;
    private WebApplicationFactory<Program>? _factory;

    public async Task InitializeAsync()
    {
        var baseHost = Environment.GetEnvironmentVariable("TEST_PG_HOST") ?? "localhost";
        var basePort = Environment.GetEnvironmentVariable("TEST_PG_PORT") ?? "5432";
        var baseUser = Environment.GetEnvironmentVariable("TEST_PG_USER") ?? "rateledger_admin";
        var basePass = Environment.GetEnvironmentVariable("TEST_PG_PASSWORD") ?? "rateledger_dev_password";

        _dbName = $"rateledger_test_{Guid.NewGuid():N}"[..30];
        _connStr = $"Host={baseHost};Port={basePort};Database={_dbName};Username={baseUser};Password={basePass}";

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _connStr,
                    ["Database:AutoSeed"] = "true"
                });
            });
        });

        // Trigger startup (migrations + RLS + seed)
        using var client = _factory.CreateClient();
        var health = await client.GetAsync("/health");
        health.EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();

        try
        {
            var builder = new NpgsqlConnectionStringBuilder(_connStr) { Database = "postgres", Pooling = false };
            await using var conn = new NpgsqlConnection(builder.ConnectionString);
            await conn.OpenAsync();
            await using var term = conn.CreateCommand();
            term.CommandText = $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{_dbName}';";
            await term.ExecuteNonQueryAsync();
            await using var drop = conn.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS \"{_dbName}\";";
            await drop.ExecuteNonQueryAsync();
        }
        catch
        {
            // ignoriši čišćenje
        }
    }

    [Fact]
    public async Task EndToEnd_KamatniList_PlanerKredita_TenantIsolation_AndMcpSecurity()
    {
        using var clientA = _factory!.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        using var clientB = _factory!.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        // 1. Samoregistracija korisnika A (kreira firmu A)
        var regA = await clientA.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(
            "Korisnik Alfa", "alfa@test.local", "Test1234", "Alfa Trgovina d.o.o.", "4200000001001", Jurisdiction.FBiH, "BAM"));
        Assert.Equal(HttpStatusCode.Created, regA.StatusCode);

        var tenantsA = await clientA.GetFromJsonAsync<List<TenantDto>>("/api/v1/tenants", JsonOpts);
        Assert.NotNull(tenantsA);
        Assert.Single(tenantsA!);
        var tenantAId = tenantsA[0].Id;

        // 2. Kreiranje kamatnog lista, unos računa i uplate + provjera obračuna i PDF/Excel izvoza
        var caseResp = await clientA.PostAsJsonAsync($"/api/v1/tenants/{tenantAId}/interest-cases", new CreateOrUpdateInterestCaseRequest(
            "KL-2026-001", "Potraživanje Kupac X", "Kupac X d.o.o.", "4200000009999", "Sarajevo", "BAM",
            new DateOnly(2026, 6, 1), InterestRateType.StatutoryFBiH, null,
            InterestCalculationMethod.Proportional, DayCountConvention.Actual365,
            PaymentAllocationOrder.PrincipalFirst, true, null));
        Assert.Equal(HttpStatusCode.Created, caseResp.StatusCode);
        var caseDetail = await caseResp.Content.ReadFromJsonAsync<InterestCaseDetailDto>(JsonOpts);
        Assert.NotNull(caseDetail);

        var invResp = await clientA.PostAsJsonAsync($"/api/v1/tenants/{tenantAId}/interest-cases/{caseDetail!.Id}/invoices",
            new UpsertInvoiceRequest("RN-001", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 15), 10_000m, "Faktura 1"));
        Assert.Equal(HttpStatusCode.Created, invResp.StatusCode);

        var payResp = await clientA.PostAsJsonAsync($"/api/v1/tenants/{tenantAId}/interest-cases/{caseDetail.Id}/payments",
            new UpsertPaymentRequest("IZV-01", new DateOnly(2026, 3, 15), 4_000m, null, "Djelimična uplata"));
        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);

        var updatedDetail = await clientA.GetFromJsonAsync<InterestCaseDetailDto>($"/api/v1/tenants/{tenantAId}/interest-cases/{caseDetail.Id}", JsonOpts);
        Assert.NotNull(updatedDetail);
        Assert.Equal(6_000m, updatedDetail!.Statement.RemainingPrincipal);
        Assert.True(updatedDetail.Statement.TotalAccruedInterest > 250m);

        var pdfInterest = await clientA.GetAsync($"/api/v1/tenants/{tenantAId}/interest-cases/{caseDetail.Id}/export/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfInterest.StatusCode);
        Assert.Equal("application/pdf", pdfInterest.Content.Headers.ContentType?.MediaType);

        var xlsxInterest = await clientA.GetAsync($"/api/v1/tenants/{tenantAId}/interest-cases/{caseDetail.Id}/export/excel");
        Assert.Equal(HttpStatusCode.OK, xlsxInterest.StatusCode);

        // 3. Planer kredita: kreiranje 2 ponude, obrnuti izračun iz EKS-a, poređenje i PDF/Excel izvoz
        var loan1Resp = await clientA.PostAsJsonAsync($"/api/v1/tenants/{tenantAId}/loan-plans", new SaveLoanPlanRequest(
            "Ponuda Banka 1", "Banka Jedan", "BAM", new DateOnly(2026, 1, 1), null,
            50_000m, 60, 5.50m, 6.20m, LoanRepaymentType.Annuity, 1.00m, 0m, LoanFeeHandling.DeductedUpfront, 5m, 100m));
        Assert.Equal(HttpStatusCode.Created, loan1Resp.StatusCode);
        var loan1 = await loan1Resp.Content.ReadFromJsonAsync<LoanPlanDetailDto>(JsonOpts);
        Assert.NotNull(loan1);
        Assert.True(loan1!.Calculation.ComputedEksPct > 5.50m);

        var loan2Resp = await clientA.PostAsJsonAsync($"/api/v1/tenants/{tenantAId}/loan-plans", new SaveLoanPlanRequest(
            "Ponuda Banka 2", "Banka Dva", "BAM", new DateOnly(2026, 1, 1), null,
            50_000m, 60, 6.40m, null, LoanRepaymentType.Annuity, 1.50m, 0m, LoanFeeHandling.DeductedUpfront, 8m, 200m));
        Assert.Equal(HttpStatusCode.Created, loan2Resp.StatusCode);

        var compare = await clientA.GetFromJsonAsync<LoanComparisonResultDto>($"/api/v1/tenants/{tenantAId}/loan-plans/compare", JsonOpts);
        Assert.NotNull(compare);
        Assert.Equal(2, compare!.Offers.Count);
        Assert.Equal(loan1.Id, compare.BestOfferPlanId);

        var reverseResp = await clientA.PostAsJsonAsync($"/api/v1/tenants/{tenantAId}/loan-plans/reverse-solve",
            new ReverseSolveRequest("FROM_EKS", 7.00m, new SaveLoanPlanRequest(
                "Reverse", "Banka", "BAM", new DateOnly(2026, 1, 1), null,
                40_000m, 48, 5m, null, LoanRepaymentType.Annuity, 1m, 0m, LoanFeeHandling.DeductedUpfront, 5m)));
        Assert.Equal(HttpStatusCode.OK, reverseResp.StatusCode);
        var reversed = await reverseResp.Content.ReadFromJsonAsync<ReverseSolveResult>(JsonOpts);
        Assert.NotNull(reversed);
        Assert.InRange(Math.Abs(reversed!.Calculation.ComputedEksPct - 7.00m), 0m, 0.05m);

        var pdfLoan = await clientA.GetAsync($"/api/v1/tenants/{tenantAId}/loan-plans/{loan1.Id}/export/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfLoan.StatusCode);

        // 4. Izolacija tenanta (korisnik B ne može vidjeti firmu A ni njene kamatne listove)
        var regB = await clientB.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(
            "Korisnik Beta", "beta@test.local", "Test1234", "Beta Usluge d.o.o.", "4200000002002", Jurisdiction.RS, "BAM"));
        Assert.Equal(HttpStatusCode.Created, regB.StatusCode);

        var forbiddenCase = await clientB.GetAsync($"/api/v1/tenants/{tenantAId}/interest-cases/{caseDetail.Id}");
        Assert.Equal(HttpStatusCode.NotFound, forbiddenCase.StatusCode);

        // 5. MCP sigurnost: cookie se odbija na /mcp, a lični Bearer token radi
        var mcpWithCookie = await clientA.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" });
        Assert.Equal(HttpStatusCode.Unauthorized, mcpWithCookie.StatusCode);

        var tokResp = await clientA.PostAsJsonAsync("/api/v1/mcp/tokens", new CreateMcpTokenRequest("Test token"));
        Assert.Equal(HttpStatusCode.Created, tokResp.StatusCode);
        var createdTok = await tokResp.Content.ReadFromJsonAsync<CreatedMcpTokenDto>(JsonOpts);
        Assert.NotNull(createdTok);
        Assert.StartsWith("rateledgermcp_", createdTok!.PlaintextToken);

        using var mcpClient = _factory.CreateClient();
        mcpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", createdTok.PlaintextToken);
        mcpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        mcpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        var mcpListResp = await mcpClient.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "tools/list",
            @params = new { }
        });
        Assert.Equal(HttpStatusCode.OK, mcpListResp.StatusCode);
        var mcpBody = await mcpListResp.Content.ReadAsStringAsync();
        Assert.Contains("kamatni_listovi", mcpBody);
        Assert.Contains("kreditni_planovi", mcpBody);
        // Samostalni korisnik nema users.all.manage pa ne smije vidjeti admin alate
        Assert.DoesNotContain("\"korisnici\"", mcpBody);
    }
}
