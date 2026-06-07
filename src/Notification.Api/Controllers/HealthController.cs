using Microsoft.AspNetCore.Mvc;

namespace Notification.Api.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet("live")]
    public IActionResult Live() => Ok(new { status = "ok", time = DateTimeOffset.UtcNow });

    [HttpGet("ready")]
    public IActionResult Ready() => Ok(new { status = "ready", time = DateTimeOffset.UtcNow });
}
