using Microsoft.AspNetCore.Mvc;
using RateLedger.Application.Services;
using RateLedger.Domain.Security;
using RateLedger.Infrastructure.Security;

namespace RateLedger.Api.Controllers;

[ApiController]
[Route("api/v1/tenants")]
public sealed class TenantsController(TenantService tenants) : ControllerBase
{
    [HttpGet]
    [HasAnyPermission(Permissions.TenantsAssignedRead, Permissions.TenantsAllRead)]
    public async Task<ActionResult<IReadOnlyList<TenantDto>>> List([FromQuery] string? search, CancellationToken ct) =>
        Ok(await tenants.ListAsync(search, ct));

    [HttpGet("{id:guid}")]
    [HasAnyPermission(Permissions.TenantsAssignedRead, Permissions.TenantsAllRead)]
    public async Task<ActionResult<TenantDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await tenants.GetAsync(id, ct));

    [HttpPost]
    [HasAnyPermission(Permissions.TenantsAssignedWrite, Permissions.TenantsAllWrite)]
    public async Task<ActionResult<TenantDto>> Create([FromBody] CreateTenantRequest request, CancellationToken ct)
    {
        var created = await tenants.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasAnyPermission(Permissions.TenantsAssignedWrite, Permissions.TenantsAllWrite)]
    public async Task<ActionResult<TenantDto>> Update(Guid id, [FromBody] UpdateTenantRequest request, CancellationToken ct) =>
        Ok(await tenants.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.TenantsAllWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await tenants.DeleteAsync(id, ct);
        return NoContent();
    }
}
