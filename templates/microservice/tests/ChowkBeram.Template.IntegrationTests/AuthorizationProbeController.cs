using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChowkBeram.Template.IntegrationTests;

[ApiController]
[Route("test-auth")]
public sealed class AuthorizationProbeController : ControllerBase
{
    // Deliberately missing authorization metadata to exercise the fallback.
    [HttpGet]
    public IActionResult DefaultAccess() => Ok();

    [HttpGet("role")]
    [Authorize(Policy = "Test.Admin")]
    public IActionResult Admin() => Ok();
}
