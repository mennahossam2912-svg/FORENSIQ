using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Integrations;

namespace ForensIQ.Infrastructure.Integrations;

/// <summary>Fails closed when configuration selects a real integration that this prototype does not provide.</summary>
public sealed class UnsupportedVolatilityRunner : IVolatilityRunner
{
    public Task<VolatilityRunResult> RunAsync(
        VolatilityRunRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(
            "Integrations:Volatility:Mode=Real is reserved but no HTTP Volatility client is wired in this prototype.");
}

/// <summary>Fails closed when configuration selects a real AI provider that this prototype does not provide.</summary>
public sealed class UnsupportedAiCorrelationProvider : IAiCorrelationProvider
{
    public Task<AiCorrelationResponse> SubmitAsync(
        AiCorrelationRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(
            "Integrations:Ai:Mode=Real is reserved but no HTTP AI client is wired in this prototype.");
}
