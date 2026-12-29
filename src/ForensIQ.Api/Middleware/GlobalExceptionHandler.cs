using ForensIQ.Core.Abstractions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ForensIQ.Api.Middleware;

/// <summary>
/// Converts unhandled exceptions into RFC 7807 responses without leaking stack traces or internal
/// exception messages to clients. Details are logged server-side with the correlation id.
/// </summary>
public sealed partial class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IClock _clock;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IClock clock)
    {
        _logger = logger;
        _clock = clock;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        var correlationId = CorrelationIdMiddleware.GetCorrelationId(httpContext);

        if (httpContext.Response.HasStarted)
        {
            LogExceptionAfterResponseStarted(
                exception,
                httpContext.Request.Method,
                httpContext.Request.Path.Value ?? string.Empty);
            return false;
        }

        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            LogRequestCancelledByClient(
                httpContext.Request.Method,
                httpContext.Request.Path.Value ?? string.Empty);
            return false;
        }

        LogUnhandledException(
            exception,
            httpContext.Request.Method,
            httpContext.Request.Path.Value ?? string.Empty,
            correlationId);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = "The request could not be completed. Quote the correlation id when reporting the issue.",
            Type = "https://httpstatuses.io/500",
            Instance = httpContext.Request.Path,
        };
        problemDetails.Extensions["correlationId"] = correlationId;
        problemDetails.Extensions["traceId"] = correlationId;
        problemDetails.Extensions["timestamp"] = _clock.UtcNow;

        await Results.Problem(problemDetails).ExecuteAsync(httpContext).ConfigureAwait(false);
        return true;
    }

    [LoggerMessage(
        EventId = 1000,
        Level = LogLevel.Error,
        Message = "Unhandled exception after the response started for {Method} {Path}")]
    private partial void LogExceptionAfterResponseStarted(Exception exception, string method, string path);

    [LoggerMessage(
        EventId = 1001,
        Level = LogLevel.Information,
        Message = "Request was cancelled by the client for {Method} {Path}")]
    private partial void LogRequestCancelledByClient(string method, string path);

    [LoggerMessage(
        EventId = 1002,
        Level = LogLevel.Error,
        Message = "Unhandled exception for {Method} {Path} (correlation {CorrelationId})")]
    private partial void LogUnhandledException(Exception exception, string method, string path, string correlationId);
}
