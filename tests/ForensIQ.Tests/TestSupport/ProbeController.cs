using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Tests.TestSupport;

/// <summary>
/// Test-only controller without an explicit [Authorize] attribute. It proves that the fallback
/// authorization policy denies anonymous access. It is registered only inside the test host.
/// </summary>
[ApiController]
[Route("api/v1/probe")]
public sealed class ProbeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { ok = true });
}

/// <summary>Test-only controller that throws so the exception handler can be verified.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/test/throw")]
public sealed class ThrowingController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() =>
        throw new InvalidOperationException("super-secret-internal-detail");
}
