using Microsoft.AspNetCore.Mvc;
using RateLedger.Application.Services;
using RateLedger.Domain.Entities;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Controllers;

[ApiController]
[Route("api/v1/interest-rates")]
public sealed class InterestRatesController(InterestRateService rates) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.RatesAllRead)]
    public async Task<ActionResult<IReadOnlyList<InterestRateEntryDto>>> List([FromQuery] Jurisdiction? jurisdiction, CancellationToken ct) =>
        Ok(await rates.ListAsync(jurisdiction, ct));

    [HttpPost]
    [HasPermission(Permissions.RatesAllWrite)]
    public async Task<ActionResult<InterestRateEntryDto>> Create([FromBody] UpsertInterestRateRequest request, CancellationToken ct) =>
        Created(string.Empty, await rates.CreateAsync(request, ct));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.RatesAllWrite)]
    public async Task<ActionResult<InterestRateEntryDto>> Update(Guid id, [FromBody] UpsertInterestRateRequest request, CancellationToken ct) =>
        Ok(await rates.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.RatesAllWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await rates.DeleteAsync(id, ct);
        return NoContent();
    }
}
