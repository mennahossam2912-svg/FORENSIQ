using ForensIQ.Api.Logging;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ForensIQ.Api.Services;

/// <summary>
/// In-process dispatcher for queued <c>JobRecords</c>. Analysis runs are enqueued by
/// <see cref="AnalysisService"/>; this worker leases them through
/// <see cref="AnalysisService.ProcessJobAsync"/> which executes the pipeline. Single-instance
/// prototype only — a real deployment needs a durable queue/worker (see ASSUMPTIONS.md).
/// </summary>
public sealed class AnalysisJobWorker : BackgroundService
{
    private const int BatchSize = 4;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<AnalysisOptions> _options;
    private readonly ILogger<AnalysisJobWorker> _logger;

    public AnalysisJobWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<AnalysisOptions> options,
        ILogger<AnalysisJobWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Value.WorkerEnabled)
        {
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Clamp(_options.Value.PollIntervalSeconds, 1, 3600));
        using var timer = new PeriodicTimer(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await DispatchBatchAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task DispatchBatchAsync(CancellationToken cancellationToken)
    {
        List<int> jobIds;
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            jobIds = await db.JobRecords
                .AsNoTracking()
                .Where(job => job.JobStatus == JobStatus.Queued)
                .OrderBy(job => job.Id)
                .Take(BatchSize)
                .Select(job => job.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var jobId in jobIds)
        {
            using var scope = _scopeFactory.CreateScope();
            var analysis = scope.ServiceProvider.GetRequiredService<AnalysisService>();
            try
            {
                await analysis.ProcessJobAsync(jobId, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                AnalysisLog.JobFailed(_logger, jobId);
            }
        }
    }
}
