namespace ForensIQ.Api.Middleware;

/// <summary>
/// Applies response hardening headers. The strict API CSP is skipped for the development-only
/// Swagger UI, which needs inline assets to render.
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private const string ApiContentSecurityPolicy =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    private readonly RequestDelegate _next;
    private readonly IHostEnvironment _environment;

    public SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
    {
        _next = next;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["X-Permitted-Cross-Domain-Policies"] = "none";

        var path = context.Request.Path;
        var isApiOrHealth = path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);

        if (isApiOrHealth)
        {
            headers["Cache-Control"] = "no-store";
            headers["Pragma"] = "no-cache";
            headers["Content-Security-Policy"] = ApiContentSecurityPolicy;
        }
        else if (!_environment.IsDevelopment())
        {
            headers["Content-Security-Policy"] = ApiContentSecurityPolicy;
        }

        await _next(context).ConfigureAwait(false);
    }
}
