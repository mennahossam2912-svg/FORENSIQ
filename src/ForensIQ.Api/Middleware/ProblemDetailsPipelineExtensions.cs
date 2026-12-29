using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace ForensIQ.Api.Middleware;

public static class ProblemDetailsPipelineExtensions
{
    /// <summary>
    /// Emits an RFC 7807 body for status-code-only responses such as 401/403/404/429 so that the API
    /// never answers with an empty body on errors.
    /// </summary>
    public static IApplicationBuilder UseProblemDetailsStatusCodePages(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseStatusCodePages(async context =>
        {
            var httpContext = context.HttpContext;
            if (httpContext.Response.HasStarted)
            {
                return;
            }

            var statusCode = httpContext.Response.StatusCode;
            var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();

            await problemDetailsService.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = statusCode,
                    Title = ReasonPhrases.GetReasonPhrase(statusCode),
                    Type = $"https://httpstatuses.io/{statusCode}",
                    Instance = httpContext.Request.Path,
                },
            }).ConfigureAwait(false);
        });
    }
}
