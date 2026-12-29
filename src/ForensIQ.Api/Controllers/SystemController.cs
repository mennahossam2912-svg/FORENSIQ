using ForensIQ.Core.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/system")]
public sealed class SystemController : ControllerBase
{
    private readonly IHostEnvironment _environment;
    private readonly IClock _clock;

    public SystemController(IHostEnvironment environment, IClock clock)
    {
        _environment = environment;
        _clock = clock;
    }

    /// <summary>
    /// Authenticated liveness/diagnostic probe. Returns no secrets and only environment metadata.
    /// </summary>
    [HttpGet("info")]
    [ProducesResponseType(typeof(SystemInfoResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<SystemInfoResponse> GetInfo()
    {
        var version = typeof(SystemController).Assembly.GetName().Version?.ToString() ?? "unknown";
        return new SystemInfoResponse("ForensIQ", _environment.EnvironmentName, version, _clock.UtcNow);
    }
}

public sealed record SystemInfoResponse(
    string Name,
    string Environment,
    string Version,
    DateTimeOffset ServerTimeUtc);
