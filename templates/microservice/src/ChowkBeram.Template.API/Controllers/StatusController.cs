using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChowkBeram.Template.API.Controllers;

[ApiController]
[Route("api/v1/status")]
[Authorize(Policy = "Authenticated")]
public sealed class StatusController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { service = "ChowkBeram.Template", status = "ok" });
}
