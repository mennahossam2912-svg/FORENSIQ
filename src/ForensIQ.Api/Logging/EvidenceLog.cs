using Microsoft.Extensions.Logging;

namespace ForensIQ.Api.Logging;

/// <summary>
/// Source-generated-style log delegates. Event ids are stable and messages contain only safe metadata:
/// ids and outcome categories, never evidence bytes, hashes supplied by clients or secrets.
/// </summary>
internal static class EvidenceLog
{
    private static readonly Action<ILogger, int, Exception?> ChunkStoreFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(5001, "EvidenceChunkStoreFailed"),
            "An evidence chunk could not be stored for session {SessionId}.");

    private static readonly Action<ILogger, int, Exception?> HashFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(5002, "EvidenceHashFailed"),
            "SHA-256 hashing failed for session {SessionId}.");

    private static readonly Action<ILogger, int, Exception?> AbortCleanupFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(5003, "EvidenceAbortCleanupFailed"),
            "Aborted upload cleanup failed for session {SessionId}.");

    private static readonly Action<ILogger, int, Exception?> RejectedCleanupFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(5004, "EvidenceRejectedCleanupFailed"),
            "Rejected upload cleanup failed for session {SessionId}.");

    private static readonly Action<ILogger, Exception?> RollbackFailedDelegate =
        LoggerMessage.Define(
            LogLevel.Warning,
            new EventId(5005, "EvidenceChunkRollbackFailed"),
            "Chunk rollback failed; the upload session must be restarted.");

    private static readonly Action<ILogger, int, string, Exception?> DeletionFailedDelegate =
        LoggerMessage.Define<int, string>(
            LogLevel.Warning,
            new EventId(5006, "RawDumpDeletionFailed"),
            "Raw dump deletion failed for evidence {EvidenceId} via {Trigger}.");

    private static readonly Action<ILogger, Exception?> SweepFailedDelegate =
        LoggerMessage.Define(
            LogLevel.Warning,
            new EventId(5007, "RawDumpSweepFailed"),
            "Raw dump sweep failed; the next interval will retry.");

    private static readonly Action<ILogger, Exception?> SweepPersistFailedDelegate =
        LoggerMessage.Define(
            LogLevel.Warning,
            new EventId(5008, "RawDumpSweepStateFailed"),
            "Raw dump sweep could not persist its failure state.");

    private static readonly Action<ILogger, int, Exception?> ExpiredCleanupFailedDelegate =
        LoggerMessage.Define<int>(
            LogLevel.Warning,
            new EventId(5009, "ExpiredUploadCleanupFailed"),
            "Expired upload cleanup failed for session {SessionId}.");

    private static readonly Action<ILogger, Exception?> ScheduledSweepFailedDelegate =
        LoggerMessage.Define(
            LogLevel.Warning,
            new EventId(5010, "ScheduledRawDumpSweepFailed"),
            "Scheduled raw dump sweep failed; a later interval will retry.");

    internal static void ChunkStoreFailed(ILogger logger, int sessionId, Exception? exception = null) =>
        ChunkStoreFailedDelegate(logger, sessionId, exception);

    internal static void HashFailed(ILogger logger, int sessionId, Exception? exception = null) =>
        HashFailedDelegate(logger, sessionId, exception);

    internal static void AbortCleanupFailed(ILogger logger, int sessionId, Exception? exception = null) =>
        AbortCleanupFailedDelegate(logger, sessionId, exception);

    internal static void RejectedCleanupFailed(ILogger logger, int sessionId, Exception? exception = null) =>
        RejectedCleanupFailedDelegate(logger, sessionId, exception);

    internal static void RollbackFailed(ILogger logger, Exception? exception = null) =>
        RollbackFailedDelegate(logger, exception);

    internal static void DeletionFailed(
        ILogger logger,
        int evidenceId,
        string trigger,
        Exception? exception = null) =>
        DeletionFailedDelegate(logger, evidenceId, trigger, exception);

    internal static void SweepFailed(ILogger logger, Exception? exception = null) =>
        SweepFailedDelegate(logger, exception);

    internal static void SweepPersistFailed(ILogger logger, Exception? exception = null) =>
        SweepPersistFailedDelegate(logger, exception);

    internal static void ExpiredCleanupFailed(ILogger logger, int sessionId, Exception? exception = null) =>
        ExpiredCleanupFailedDelegate(logger, sessionId, exception);

    internal static void ScheduledSweepFailed(ILogger logger, Exception? exception = null) =>
        ScheduledSweepFailedDelegate(logger, exception);
}
