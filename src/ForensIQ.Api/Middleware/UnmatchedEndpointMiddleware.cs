namespace ForensIQ.Api.Middleware;

/// <summary>
/// Returns 404 for routes that do not match any endpoint before authorization runs. Without this,
/// the fallback authorization policy would answer 401 for unknown URLs, which hides the difference
/// between "not found" and "not authenticated" and is confusing for clients.
/// </summary>
public sealed class UnmatchedEndpointMiddleware
{
    private readonly RequestDelegate _next;

    public UnmatchedEndpointMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.GetEndpoint() is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await _next(context).ConfigureAwait(false);
    }
}
