using FluentValidation;
using FluentValidation.Results;
using ForensIQ.Api.Middleware;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ForensIQ.Api.Validation;

/// <summary>
/// Runs the registered FluentValidation validator for every action argument and returns an RFC 7807
/// validation problem without leaking exception details. Explicit validators keep the pipeline
/// observable and testable.
/// </summary>
public sealed class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var validationContext = new ValidationContext<object>(argument);
            var result = await validator
                .ValidateAsync(validationContext, context.HttpContext.RequestAborted)
                .ConfigureAwait(false);

            if (result.IsValid)
            {
                continue;
            }

            context.Result = CreateValidationProblem(context.HttpContext, result.Errors);
            return;
        }

        await next().ConfigureAwait(false);
    }

    private static ObjectResult CreateValidationProblem(HttpContext httpContext, IReadOnlyList<ValidationFailure> failures)
    {
        var modelState = new ModelStateDictionary();
        foreach (var failure in failures)
        {
            modelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
        }

        var problem = new ValidationProblemDetails(modelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
            Detail = "Correct the highlighted fields and retry.",
            Type = "https://httpstatuses.io/400",
            Instance = httpContext.Request.Path,
        };

        problem.Extensions["correlationId"] = CorrelationIdMiddleware.GetCorrelationId(httpContext);
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" },
        };
    }
}
