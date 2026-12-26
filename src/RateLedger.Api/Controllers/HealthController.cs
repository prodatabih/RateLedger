using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RateLedger.Api.Mcp;

namespace RateLedger.Api.Controllers;

[ApiController]
[Route("api/v1/health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    [HttpGet("/health")]
    [AllowAnonymous]
    [NoMcp("Tehnički endpoint za provjeru zdravlja aplikacije.")]
    public IActionResult Get() => Ok(new { status = "ok", service = "RateLedger", version = "1.0.0" });
}
