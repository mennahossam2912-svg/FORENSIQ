using ForensIQ.Api.Middleware;
using ForensIQ.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Controllers;

/// <summary>
/// Shared controller helpers. Expected service failures become RFC 7807 responses with the
/// correlation id attached; controllers never leak exception messages.
/// </summary>
public abstract class ApiControllerBase : ControllerBase
{
    protected ObjectResult ProblemFrom(ServiceError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var problem = new ProblemDetails
        {
            Status = error.StatusCode,
            Title = error.Title,
            Detail = error.Detail,
            Type = $"https://httpstatuses.io/{error.StatusCode}",
            Instance = HttpContext.Request.Path,
        };

        problem.Extensions["correlationId"] = CorrelationIdMiddleware.GetCorrelationId(HttpContext);
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;

        return new ObjectResult(problem)
        {
            StatusCode = error.StatusCode,
            ContentTypes = { "application/problem+json" },
        };
    }

    protected ObjectResult CsrfProblem() => ProblemFrom(new ServiceError(
        StatusCodes.Status403Forbidden,
        "Request verification failed.",
        "A valid CSRF token is required. Reload the page and try again."));
}
