using ForensIQ.Core.Integrations;

namespace ForensIQ.Core.Abstractions;

/// <summary>
/// Port for the single logical AI correlation submission of an analysis run. Implementations receive
/// normalized metadata only and must return the advisory contract in docs/AI_API_CONTRACT.md.
/// </summary>
public interface IAiCorrelationProvider
{
    Task<AiCorrelationResponse> SubmitAsync(
        AiCorrelationRequest request,
        CancellationToken cancellationToken = default);
}
