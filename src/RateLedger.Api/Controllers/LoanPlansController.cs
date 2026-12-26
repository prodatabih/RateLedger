using Microsoft.AspNetCore.Mvc;
using RateLedger.Api.Mcp;
using RateLedger.Application.Abstractions;
using RateLedger.Application.Engine;
using RateLedger.Application.Services;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Controllers;

[ApiController]
[Route("api/v1/tenants/{tenantId:guid}/loan-plans")]
public sealed class LoanPlansController(
    LoanPlanService loans,
    ILoanPlanExporter exporter) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.LoansAssignedRead)]
    public async Task<ActionResult<IReadOnlyList<LoanPlanSummaryDto>>> List(Guid tenantId, [FromQuery] string? search, CancellationToken ct) =>
        Ok(await loans.ListAsync(tenantId, search, ct));

    [HttpGet("{planId:guid}")]
    [HasPermission(Permissions.LoansAssignedRead)]
    public async Task<ActionResult<LoanPlanDetailDto>> GetDetail(Guid tenantId, Guid planId, CancellationToken ct) =>
        Ok(await loans.GetDetailAsync(tenantId, planId, ct));

    [HttpPost("simulate")]
    [HasPermission(Permissions.LoansAssignedRead)]
    public async Task<ActionResult<LoanCalculationResult>> Simulate(Guid tenantId, [FromBody] SaveLoanPlanRequest request, CancellationToken ct) =>
        Ok(await loans.SimulateAsync(tenantId, request, ct));

    [HttpPost("reverse-solve")]
    [HasPermission(Permissions.LoansAssignedRead)]
    public async Task<ActionResult<ReverseSolveResult>> ReverseSolve(Guid tenantId, [FromBody] ReverseSolveRequest request, CancellationToken ct) =>
        Ok(await loans.ReverseSolveAsync(tenantId, request, ct));

    [HttpGet("compare")]
    [HasPermission(Permissions.LoansAssignedRead)]
    public async Task<ActionResult<LoanComparisonResultDto>> Compare(Guid tenantId, [FromQuery] Guid[]? planIds, CancellationToken ct) =>
        Ok(await loans.CompareAsync(tenantId, planIds ?? [], ct));

    [HttpPost]
    [HasPermission(Permissions.LoansAssignedWrite)]
    public async Task<ActionResult<LoanPlanDetailDto>> Create(Guid tenantId, [FromBody] SaveLoanPlanRequest request, CancellationToken ct)
    {
        var created = await loans.CreateAsync(tenantId, request, ct);
        return CreatedAtAction(nameof(GetDetail), new { tenantId, planId = created.Id }, created);
    }

    [HttpPut("{planId:guid}")]
    [HasPermission(Permissions.LoansAssignedWrite)]
    public async Task<ActionResult<LoanPlanDetailDto>> Update(Guid tenantId, Guid planId, [FromBody] SaveLoanPlanRequest request, CancellationToken ct) =>
        Ok(await loans.UpdateAsync(tenantId, planId, request, ct));

    [HttpDelete("{planId:guid}")]
    [HasPermission(Permissions.LoansAssignedWrite)]
    public async Task<IActionResult> Delete(Guid tenantId, Guid planId, CancellationToken ct)
    {
        await loans.DeleteAsync(tenantId, planId, ct);
        return NoContent();
    }

    [HttpGet("{planId:guid}/export/excel")]
    [HasPermission(Permissions.LoansAssignedExport)]
    [NoMcp("Preuzimanje Excel otplatnog plana kredita — strukturisani podaci su dostupni kroz alat detalji_kredita.")]
    public async Task<IActionResult> ExportExcel(Guid tenantId, Guid planId, CancellationToken ct)
    {
        var detail = await loans.GetDetailAsync(tenantId, planId, ct);
        var bytes = exporter.ExportToExcel(detail.Calculation);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"otplatni_plan_{detail.Id:N}.xlsx");
    }

    [HttpGet("{planId:guid}/export/pdf")]
    [HasPermission(Permissions.LoansAssignedExport)]
    [NoMcp("Preuzimanje PDF otplatnog plana kredita — strukturisani podaci su dostupni kroz alat detalji_kredita.")]
    public async Task<IActionResult> ExportPdf(Guid tenantId, Guid planId, CancellationToken ct)
    {
        var detail = await loans.GetDetailAsync(tenantId, planId, ct);
        var bytes = exporter.ExportToPdf(detail.Calculation);
        return File(bytes, "application/pdf", $"otplatni_plan_{detail.Id:N}.pdf");
    }
}
