using Microsoft.AspNetCore.Mvc;
using RateLedger.Api.Mcp;
using RateLedger.Application.Abstractions;
using RateLedger.Application.Services;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Controllers;

[ApiController]
[Route("api/v1/tenants/{tenantId:guid}/interest-cases")]
public sealed class InterestCasesController(
    InterestCaseService cases,
    IInterestStatementExporter exporter) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.InterestAssignedRead)]
    public async Task<ActionResult<IReadOnlyList<InterestCaseSummaryDto>>> List(Guid tenantId, [FromQuery] string? search, CancellationToken ct) =>
        Ok(await cases.ListAsync(tenantId, search, ct));

    [HttpGet("{caseId:guid}")]
    [HasPermission(Permissions.InterestAssignedRead)]
    public async Task<ActionResult<InterestCaseDetailDto>> GetDetail(Guid tenantId, Guid caseId, [FromQuery] DateOnly? calculationDate, CancellationToken ct) =>
        Ok(await cases.GetDetailAsync(tenantId, caseId, calculationDate, ct));

    [HttpPost]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<ActionResult<InterestCaseDetailDto>> Create(Guid tenantId, [FromBody] CreateOrUpdateInterestCaseRequest request, CancellationToken ct)
    {
        var created = await cases.CreateAsync(tenantId, request, ct);
        return CreatedAtAction(nameof(GetDetail), new { tenantId, caseId = created.Id }, created);
    }

    [HttpPut("{caseId:guid}")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<ActionResult<InterestCaseDetailDto>> Update(Guid tenantId, Guid caseId, [FromBody] CreateOrUpdateInterestCaseRequest request, CancellationToken ct) =>
        Ok(await cases.UpdateAsync(tenantId, caseId, request, ct));

    [HttpDelete("{caseId:guid}")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<IActionResult> Delete(Guid tenantId, Guid caseId, CancellationToken ct)
    {
        await cases.DeleteAsync(tenantId, caseId, ct);
        return NoContent();
    }

    [HttpPost("{caseId:guid}/invoices")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<ActionResult<InterestInvoiceDto>> AddInvoice(Guid tenantId, Guid caseId, [FromBody] UpsertInvoiceRequest request, CancellationToken ct) =>
        Created(string.Empty, await cases.AddInvoiceAsync(tenantId, caseId, request, ct));

    [HttpDelete("{caseId:guid}/invoices/{invoiceId:guid}")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<IActionResult> DeleteInvoice(Guid tenantId, Guid caseId, Guid invoiceId, CancellationToken ct)
    {
        await cases.DeleteInvoiceAsync(tenantId, caseId, invoiceId, ct);
        return NoContent();
    }

    [HttpPost("{caseId:guid}/payments")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<ActionResult<InterestPaymentDto>> AddPayment(Guid tenantId, Guid caseId, [FromBody] UpsertPaymentRequest request, CancellationToken ct) =>
        Created(string.Empty, await cases.AddPaymentAsync(tenantId, caseId, request, ct));

    [HttpDelete("{caseId:guid}/payments/{paymentId:guid}")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<IActionResult> DeletePayment(Guid tenantId, Guid caseId, Guid paymentId, CancellationToken ct)
    {
        await cases.DeletePaymentAsync(tenantId, caseId, paymentId, ct);
        return NoContent();
    }

    [HttpPost("{caseId:guid}/expenses")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<ActionResult<InterestExpenseDto>> AddExpense(Guid tenantId, Guid caseId, [FromBody] UpsertExpenseRequest request, CancellationToken ct) =>
        Created(string.Empty, await cases.AddExpenseAsync(tenantId, caseId, request, ct));

    [HttpDelete("{caseId:guid}/expenses/{expenseId:guid}")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    public async Task<IActionResult> DeleteExpense(Guid tenantId, Guid caseId, Guid expenseId, CancellationToken ct)
    {
        await cases.DeleteExpenseAsync(tenantId, caseId, expenseId, ct);
        return NoContent();
    }

    [HttpPost("{caseId:guid}/import")]
    [HasPermission(Permissions.InterestAssignedWrite)]
    [NoMcp("Učitavanje binarnih XLSX/CSV fajlova vrši se kroz web interfejs aplikacije.")]
    public async Task<ActionResult<ImportInterestItemsResultDto>> ImportItems(Guid tenantId, Guid caseId, [FromBody] ImportInterestItemsRequest request, CancellationToken ct) =>
        Ok(await cases.ImportItemsAsync(tenantId, caseId, request, ct));

    [HttpGet("import-template")]
    [HasPermission(Permissions.InterestAssignedRead)]
    [NoMcp("Preuzimanje Excel šablona za uvoz stavki namijenjeno je web pregledaču.")]
    public IActionResult DownloadImportTemplate(Guid tenantId)
    {
        var bytes = exporter.ExportImportTemplateExcel();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "kamatni_list_sablon.xlsx");
    }

    [HttpGet("{caseId:guid}/export/excel")]
    [HasPermission(Permissions.InterestAssignedExport)]
    [NoMcp("Preuzimanje binarnog Excel fajla kamatnog lista — strukturisani podaci su dostupni kroz alat detalji_kamatnog_lista.")]
    public async Task<IActionResult> ExportExcel(Guid tenantId, Guid caseId, [FromQuery] DateOnly? calculationDate, CancellationToken ct)
    {
        var stmt = await cases.ComputeStatementAsync(tenantId, caseId, calculationDate, ct);
        var bytes = exporter.ExportToExcel(stmt);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"kamatni_list_{stmt.CaseNumber}.xlsx");
    }

    [HttpGet("{caseId:guid}/export/pdf")]
    [HasPermission(Permissions.InterestAssignedExport)]
    [NoMcp("Preuzimanje PDF kamatnog lista — strukturisani podaci su dostupni kroz alat detalji_kamatnog_lista.")]
    public async Task<IActionResult> ExportPdf(Guid tenantId, Guid caseId, [FromQuery] DateOnly? calculationDate, CancellationToken ct)
    {
        var stmt = await cases.ComputeStatementAsync(tenantId, caseId, calculationDate, ct);
        var bytes = exporter.ExportToPdf(stmt);
        return File(bytes, "application/pdf", $"kamatni_list_{stmt.CaseNumber}.pdf");
    }
}
