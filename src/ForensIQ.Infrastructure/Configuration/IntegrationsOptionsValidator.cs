using ForensIQ.Core.Configuration;
using Microsoft.Extensions.Options;

namespace ForensIQ.Infrastructure.Configuration;

public sealed class IntegrationsOptionsValidator : IValidateOptions<IntegrationsOptions>
{
    public ValidateOptionsResult Validate(string? name, IntegrationsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();
        ValidateEndpoint("Integrations:Volatility", options.Volatility, errors);
        ValidateEndpoint("Integrations:Ai", options.Ai, errors);

        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(errors);
    }

    private static void ValidateEndpoint(string prefix, IntegrationEndpointOptions endpoint, List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(errors);

        if (!Enum.IsDefined(endpoint.Mode))
        {
            errors.Add($"{prefix}:Mode must be either Mock or Real.");
            return;
        }

        if (endpoint.Mode != IntegrationMode.Real)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(endpoint.ApiKey))
        {
            errors.Add($"{prefix}:ApiKey is required when {prefix}:Mode is Real.");
        }

        if (string.IsNullOrWhiteSpace(endpoint.BaseUrl))
        {
            errors.Add($"{prefix}:BaseUrl is required when {prefix}:Mode is Real.");
            return;
        }

        if (!Uri.TryCreate(endpoint.BaseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            errors.Add($"{prefix}:BaseUrl must be an absolute http(s) URL.");
            return;
        }

        if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback)
        {
            errors.Add($"{prefix}:BaseUrl must use https outside loopback addresses.");
        }
    }
}
