using Microsoft.Extensions.Logging;

namespace ForensIQ.Api.Logging;

/// <summary>
/// Safe analysis log templates. Only ids and outcome categories are logged; no evidence bytes,
/// normalized payloads, AI prompts/responses or exception messages from untrusted integrations.
/// </summary>
internal static class AnalysisLog
{
    private static readonly Action<ILogger, int, Exception?> PipelineFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(6001, "AnalysisPipelineFailed"),
            "Analysis run {AnalysisRunId} failed; the safe failure reason was persisted.");

    private static readonly Action<ILogger, int, Exception?> StageFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(6002, "AnalysisStageFailed"),
            "A stage failed for analysis run {AnalysisRunId}.");

    private static readonly Action<ILogger, int, Exception?> CleanupFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(6003, "AnalysisCleanupFailed"),
            "Terminal raw-dump deletion failed for analysis run {AnalysisRunId}; the sweep remains active.");

    private static readonly Action<ILogger, int, Exception?> JobFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(6004, "AnalysisJobFailed"),
            "Background analysis job {JobId} failed and will not be automatically resubmitted.");

    internal static void PipelineFailed(ILogger logger, int analysisRunId, Exception? exception = null) =>
        PipelineFailedDelegate(logger, analysisRunId, exception);

    internal static void StageFailed(ILogger logger, int analysisRunId, Exception? exception = null) =>
        StageFailedDelegate(logger, analysisRunId, exception);

    internal static void CleanupFailed(ILogger logger, int analysisRunId, Exception? exception = null) =>
        CleanupFailedDelegate(logger, analysisRunId, exception);

    internal static void JobFailed(ILogger logger, int jobId, Exception? exception = null) =>
        JobFailedDelegate(logger, jobId, exception);
}
