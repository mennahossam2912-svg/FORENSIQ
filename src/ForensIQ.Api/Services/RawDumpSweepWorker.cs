using ForensIQ.Api.Logging;
using ForensIQ.Core.Configuration;
using Microsoft.Extensions.Options;

namespace ForensIQ.Api.Services;

/// <summary>
/// In-process periodic trigger for <see cref="RawDumpSweeper"/>. The work itself is represented by
/// durable <c>JobRecords</c>; this prototype is single-instance only (see ASSUMPTIONS.md).
/// </summary>
public sealed class RawDumpSweepWorker : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<StorageOptions> _options;
    private readonly ILogger<RawDumpSweepWorker> _logger;

    public RawDumpSweepWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<StorageOptions> options,
        ILogger<RawDumpSweepWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Value.SweepEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.Value.SweepIntervalSeconds));

        try
        {
            await Task.Delay(InitialDelay, stoppingToken).ConfigureAwait(false);

            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                using var scope = _scopeFactory.CreateScope();
                var sweeper = scope.ServiceProvider.GetRequiredService<RawDumpSweeper>();

                try
                {
                    await sweeper.SweepAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception)
                {
                    EvidenceLog.ScheduledSweepFailed(_logger);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }
}
