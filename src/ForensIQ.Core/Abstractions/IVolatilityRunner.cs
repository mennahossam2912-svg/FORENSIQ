using ForensIQ.Core.Integrations;

namespace ForensIQ.Core.Abstractions;

/// <summary>
/// Port for one Volatility processing attempt. The implementation never executes evidence bytes and
/// never decides whether the raw dump can be retained; cleanup is owned by the pipeline finally block.
/// </summary>
public interface IVolatilityRunner
{
    Task<VolatilityRunResult> RunAsync(
        VolatilityRunRequest request,
        CancellationToken cancellationToken = default);
}
