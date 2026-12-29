using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using ForensIQ.Api.Contracts.Evidence;
using ForensIQ.Api.Logging;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Pagination;
using ForensIQ.Core.Security;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ForensIQ.Api.Services;

public sealed record EvidenceDownload(Stream Content, string FileName, string ContentType);

/// <summary>
/// Resumable evidence upload, server-side SHA-256, chain of custody and evidence reads. Every
/// operation resolves case access before acting; storage paths are always server-generated.
/// </summary>
public sealed class EvidenceService
{
    private const string EvidenceEntityType = "Evidence";
    private const string ContentType = "application/octet-stream";
    private const int BufferSize = 81_920;

    private static readonly SemaphoreSlim UploadGate = new(1, 1);
    private static readonly UploadSessionStatus[] UploadableStatuses =
    [
        UploadSessionStatus.Created,
        UploadSessionStatus.Uploading,
        UploadSessionStatus.Paused,
    ];

    private readonly AppDbContext _db;
    private readonly CaseAccessService _caseAccess;
    private readonly EvidenceAccessService _evidenceAccess;
    private readonly IEvidenceStorage _storage;
    private readonly IClock _clock;
    private readonly AuditService _audit;
    private readonly CustodyService _custody;
    private readonly IOptions<StorageOptions> _options;
    private readonly ILogger<EvidenceService> _logger;

    public EvidenceService(
        AppDbContext db,
        CaseAccessService caseAccess,
        EvidenceAccessService evidenceAccess,
        IEvidenceStorage storage,
        IClock clock,
        AuditService audit,
        CustodyService custody,
        IOptions<StorageOptions> options,
        ILogger<EvidenceService> logger)
    {
        _db = db;
        _caseAccess = caseAccess;
        _evidenceAccess = evidenceAccess;
        _storage = storage;
        _clock = clock;
        _audit = audit;
        _custody = custody;
        _options = options;
        _logger = logger;
    }

    public async Task<ServiceResult<UploadStartResponse>> StartAsync(
        int userId,
        int caseId,
        StartUploadRequest request,
        CancellationToken cancellationToken)
    {
        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<UploadStartResponse>.Fail(EvidenceErrors.NotFound());
        }

        if (!caseAccess.Membership.CanSupervise && !caseAccess.IsAssigned)
        {
            return ServiceResult<UploadStartResponse>.Fail(EvidenceErrors.Forbidden());
        }

        var sanitizedFileName = UploadRules.SanitizeFileName(request.FileName);
        var extension = UploadRules.NormalizeExtension(Path.GetExtension(sanitizedFileName));
        var storageName = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() + extension;
        var storagePath = $"evidence/{caseId.ToString(CultureInfo.InvariantCulture)}/{storageName}";
        var now = _clock.UtcNow.UtcDateTime;

        var evidence = new Evidence
        {
            CaseId = caseId,
            UploadedByUserId = userId,
            FileName = sanitizedFileName,
            Description = Normalize(request.Description),
            StorageName = storageName,
            StoragePath = storagePath,
            ContentType = ContentType,
            EvidenceType = (EvidenceType)request.EvidenceType,
            EvidenceStatus = EvidenceStatus.Created,
            SizeBytes = request.SizeBytes,
            IntegrityHash = string.Empty,
            HashAlgorithm = "SHA-256",
            UploadedAtUtc = now,
            RawDumpDeletionOutcome = DeletionOutcome.NotRequested,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        var session = new UploadSession
        {
            Evidence = evidence,
            CreatedByUserId = userId,
            UploadSessionStatus = UploadSessionStatus.Created,
            ChunkSizeBytes = request.ChunkSizeBytes,
            TotalChunks = request.TotalChunks,
            TotalBytes = request.SizeBytes,
            ReceivedBytes = 0,
            ReceivedChunksJson = "[]",
            ExpiresAtUtc = now.AddHours(_options.Value.SessionTtlHours),
            CreatedAtUtc = now,
            LastActivityAtUtc = now,
        };

        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);

            _db.UploadSessions.Add(session);
            _custody.Record(
                evidence.Id,
                CustodyAction.Created,
                userId,
                null,
                JsonDetails(new { fileName = sanitizedFileName, sizeBytes = request.SizeBytes }),
                evidence);

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            _audit.Record(
                AuditAction.EvidenceUploaded,
                caseAccess.Case.WorkspaceId,
                userId,
                EvidenceEntityType,
                evidence.Id.ToString(CultureInfo.InvariantCulture),
                new { started = true, sizeBytes = request.SizeBytes, totalChunks = request.TotalChunks });

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        });

        var mappedEvidence = await MapEvidenceAsync(evidence, cancellationToken).ConfigureAwait(false);
        return ServiceResult<UploadStartResponse>.Ok(
            new UploadStartResponse(mappedEvidence, MapSession(session)));
    }

    public async Task<ServiceResult<UploadSessionResponse>> GetSessionAsync(
        int userId,
        int sessionId,
        CancellationToken cancellationToken)
    {
        var found = await _evidenceAccess
            .FindSessionAsync(userId, sessionId, cancellationToken)
            .ConfigureAwait(false);

        return found is null
            ? ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.NotFound())
            : ServiceResult<UploadSessionResponse>.Ok(MapSession(found.Value.Session));
    }

    public async Task<ServiceResult<UploadSessionResponse>> UploadChunkAsync(
        int userId,
        int sessionId,
        ChunkUploadRequest request,
        CancellationToken cancellationToken)
    {
        await UploadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var found = await _evidenceAccess
                .FindSessionAsync(userId, sessionId, cancellationToken)
                .ConfigureAwait(false);

            if (found is null)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.NotFound());
            }

            var now = _clock.UtcNow.UtcDateTime;
            var snapshot = found.Value.Session;

            if (!UploadableStatuses.Contains(snapshot.UploadSessionStatus))
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Conflict(
                    "Upload session is closed.",
                    "Start a new upload to send more chunks."));
            }

            if (snapshot.ExpiresAtUtc <= now)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Conflict(
                    "Upload session expired.",
                    "Start a new upload and resend the remaining chunks."));
            }

            if (request.Chunk is null || request.Chunk.Length == 0)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Unprocessable(
                    "Empty chunk.",
                    "The chunk field must contain bytes."));
            }

            var expectedLength = ExpectedChunkLength(snapshot, request.Index);
            if (request.Chunk.Length != expectedLength)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Unprocessable(
                    "Unexpected chunk size.",
                    $"Chunk {request.Index} must contain exactly {expectedLength} bytes."));
            }

            var received = new List<int>(ParseChunks(snapshot.ReceivedChunksJson));
            if (received.Contains(request.Index))
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Conflict(
                    "Chunk already received.",
                    $"Chunk {request.Index} has already been stored."));
            }

            if (request.Index != received.Count)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Conflict(
                    "Chunks must be sequential.",
                    $"Chunk {received.Count} is expected next."));
            }

            var session = await _db.UploadSessions
                .FirstOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken)
                .ConfigureAwait(false);
            var evidence = await _db.Evidence
                .FirstOrDefaultAsync(candidate => candidate.Id == snapshot.EvidenceId, cancellationToken)
                .ConfigureAwait(false);

            if (session is null || evidence is null)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.NotFound());
            }

            var isFirstChunk = request.Index == 0;
            var fileExisted = _storage.Exists(evidence.StoragePath);
            var previousLength = fileExisted ? _storage.GetLength(evidence.StoragePath) : 0;

            if (!isFirstChunk && !fileExisted)
            {
                session.UploadSessionStatus = UploadSessionStatus.Aborted;
                session.FailureReason = "The upload file is missing; start a new upload.";
                session.LastActivityAtUtc = now;
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Conflict(
                    "Upload file is missing.",
                    "Start a new upload and resend all chunks."));
            }

            try
            {
                await using var destination = isFirstChunk
                    ? await _storage.OpenWriteAsync(evidence.StoragePath, cancellationToken).ConfigureAwait(false)
                    : await _storage.OpenAppendAsync(evidence.StoragePath, cancellationToken).ConfigureAwait(false);

                await using var source = request.Chunk.OpenReadStream();
                await CopyExactAsync(source, destination, expectedLength, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
            {
                await RollbackChunkAsync(evidence.StoragePath, fileExisted, previousLength, cancellationToken)
                    .ConfigureAwait(false);
                EvidenceLog.ChunkStoreFailed(_logger, sessionId);
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Unprocessable(
                    "Chunk could not be stored.",
                    "Retry the chunk. No partial bytes from this chunk were kept."));
            }

            received.Add(request.Index);
            received.Sort();

            session.ReceivedBytes += expectedLength;
            session.ReceivedChunksJson = JsonSerializer.Serialize(received);
            session.UploadSessionStatus = UploadSessionStatus.Uploading;
            session.LastActivityAtUtc = now;

            evidence.EvidenceStatus = EvidenceStatus.Uploading;
            evidence.UpdatedAtUtc = now;

            if (received.Count == 1)
            {
                _custody.Record(
                    evidence.Id,
                    CustodyAction.UploadStarted,
                    userId,
                    null,
                    JsonDetails(new { totalBytes = session.TotalBytes, totalChunks = session.TotalChunks }));
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return ServiceResult<UploadSessionResponse>.Ok(MapSession(session));
        }
        finally
        {
            UploadGate.Release();
        }
    }

    public async Task<ServiceResult<UploadCompleteResponse>> CompleteAsync(
        int userId,
        int sessionId,
        CompleteUploadRequest request,
        CancellationToken cancellationToken)
    {
        await UploadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var found = await _evidenceAccess
                .FindSessionAsync(userId, sessionId, cancellationToken)
                .ConfigureAwait(false);

            if (found is null)
            {
                return ServiceResult<UploadCompleteResponse>.Fail(EvidenceErrors.NotFound());
            }

            var snapshot = found.Value.Session;
            if (!UploadableStatuses.Contains(snapshot.UploadSessionStatus))
            {
                return ServiceResult<UploadCompleteResponse>.Fail(EvidenceErrors.Conflict(
                    "Upload session is closed.",
                    "Start a new upload to retry."));
            }

            var received = ParseChunks(snapshot.ReceivedChunksJson);
            if (received.Length != snapshot.TotalChunks || snapshot.ReceivedBytes != snapshot.TotalBytes)
            {
                return ServiceResult<UploadCompleteResponse>.Fail(EvidenceErrors.Unprocessable(
                    "Upload is incomplete.",
                    $"Received {snapshot.ReceivedBytes} of {snapshot.TotalBytes} bytes in {received.Length} of {snapshot.TotalChunks} chunks."));
            }

            var session = await _db.UploadSessions
                .FirstOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken)
                .ConfigureAwait(false);
            var evidence = await _db.Evidence
                .FirstOrDefaultAsync(candidate => candidate.Id == snapshot.EvidenceId, cancellationToken)
                .ConfigureAwait(false);

            if (session is null || evidence is null)
            {
                return ServiceResult<UploadCompleteResponse>.Fail(EvidenceErrors.NotFound());
            }

            if (!_storage.Exists(evidence.StoragePath) ||
                _storage.GetLength(evidence.StoragePath) != snapshot.TotalBytes)
            {
                return ServiceResult<UploadCompleteResponse>.Fail(EvidenceErrors.Unprocessable(
                    "Uploaded file size is wrong.",
                    "Start a new upload and resend all chunks."));
            }

            string computedHash;
            try
            {
                computedHash = await ComputeSha256Async(
                        evidence.StoragePath,
                        snapshot.TotalBytes,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                EvidenceLog.HashFailed(_logger, sessionId);
                return ServiceResult<UploadCompleteResponse>.Fail(EvidenceErrors.Unprocessable(
                    "Integrity hash could not be computed.",
                    "Retry the upload completion."));
            }

            if (!UploadRules.IsPlausibleMemoryImage(evidence.StorageName, snapshot.TotalBytes))
            {
                return await RejectUploadAsync(
                        session,
                        evidence,
                        "Format plausibility check failed.",
                        found.Value.Evidence.CaseAccess.Case.WorkspaceId,
                        userId,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            if (!string.IsNullOrWhiteSpace(request.ClientSha256) &&
                !string.Equals(request.ClientSha256, computedHash, StringComparison.OrdinalIgnoreCase))
            {
                return await RejectUploadAsync(
                        session,
                        evidence,
                        "Client SHA-256 did not match the server-computed hash.",
                        found.Value.Evidence.CaseAccess.Case.WorkspaceId,
                        userId,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            var now = _clock.UtcNow.UtcDateTime;
            session.UploadSessionStatus = UploadSessionStatus.Completed;
            session.LastActivityAtUtc = now;
            session.CompletedAtUtc = now;

            evidence.EvidenceStatus = EvidenceStatus.Uploaded;
            evidence.IntegrityHash = computedHash;
            evidence.HashAlgorithm = "SHA-256";
            evidence.UpdatedAtUtc = now;

            _custody.Record(
                evidence.Id,
                CustodyAction.UploadCompleted,
                userId,
                computedHash,
                JsonDetails(new { sizeBytes = snapshot.TotalBytes, chunks = snapshot.TotalChunks }));
            _custody.Record(
                evidence.Id,
                CustodyAction.HashVerified,
                userId,
                computedHash,
                JsonDetails(new { algorithm = "SHA-256", serverComputed = true }));

            _audit.Record(
                AuditAction.EvidenceUploaded,
                found.Value.Evidence.CaseAccess.Case.WorkspaceId,
                userId,
                EvidenceEntityType,
                evidence.Id.ToString(CultureInfo.InvariantCulture),
                new { completed = true, sizeBytes = snapshot.TotalBytes });

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            var mapped = await MapEvidenceAsync(evidence, cancellationToken).ConfigureAwait(false);
            return ServiceResult<UploadCompleteResponse>.Ok(
                new UploadCompleteResponse(mapped, MapSession(session)));
        }
        finally
        {
            UploadGate.Release();
        }
    }

    public async Task<ServiceResult<UploadSessionResponse>> AbortAsync(
        int userId,
        int sessionId,
        CancellationToken cancellationToken)
    {
        await UploadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var found = await _evidenceAccess
                .FindSessionAsync(userId, sessionId, cancellationToken)
                .ConfigureAwait(false);

            if (found is null)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.NotFound());
            }

            var snapshot = found.Value.Session;
            if (!UploadableStatuses.Contains(snapshot.UploadSessionStatus))
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.Conflict(
                    "Upload session is closed.",
                    "Start a new upload instead."));
            }

            var session = await _db.UploadSessions
                .FirstOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken)
                .ConfigureAwait(false);
            var evidence = await _db.Evidence
                .FirstOrDefaultAsync(candidate => candidate.Id == snapshot.EvidenceId, cancellationToken)
                .ConfigureAwait(false);

            if (session is null || evidence is null)
            {
                return ServiceResult<UploadSessionResponse>.Fail(EvidenceErrors.NotFound());
            }

            var now = _clock.UtcNow.UtcDateTime;
            session.UploadSessionStatus = UploadSessionStatus.Aborted;
            session.FailureReason = "Upload aborted by the uploader.";
            session.LastActivityAtUtc = now;
            evidence.EvidenceStatus = EvidenceStatus.Failed;
            evidence.UpdatedAtUtc = now;

            try
            {
                await _storage.DeleteAsync(evidence.StoragePath, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                EvidenceLog.AbortCleanupFailed(_logger, sessionId);
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return ServiceResult<UploadSessionResponse>.Ok(MapSession(session));
        }
        finally
        {
            UploadGate.Release();
        }
    }

    public async Task<ServiceResult<PagedResult<EvidenceSummaryResponse>>> ListAsync(
        int userId,
        int caseId,
        EvidenceListQuery query,
        CancellationToken cancellationToken)
    {
        var caseAccess = await _caseAccess
            .FindReadableAsync(userId, caseId, cancellationToken)
            .ConfigureAwait(false);

        if (caseAccess is null)
        {
            return ServiceResult<PagedResult<EvidenceSummaryResponse>>.Fail(EvidenceErrors.NotFound());
        }

        if (query.IncludeDeleted && !caseAccess.Membership.CanSupervise)
        {
            return ServiceResult<PagedResult<EvidenceSummaryResponse>>.Fail(EvidenceErrors.Forbidden());
        }

        var page = new PageRequest { Page = query.Page, PageSize = query.PageSize }.Normalized();
        IQueryable<Evidence> source = query.IncludeDeleted
            ? _db.Evidence.IgnoreQueryFilters().AsNoTracking()
            : _db.Evidence.AsNoTracking();

        var scoped = source.Where(evidence => evidence.CaseId == caseId);
        if (query.Status is { } status)
        {
            scoped = scoped.Where(evidence => evidence.EvidenceStatus == (EvidenceStatus)status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Indexed-prefix rule: the trimmed term becomes a parameterised LIKE 'term%' against
            // FileName and IntegrityHash (both indexed), never an infix/fuzzy match. A fully numeric
            // term also matches the exact evidence id.
            var term = query.Search.Trim();
            var numericId = int.TryParse(
                    term,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedId)
                ? parsedId
                : (int?)null;

            scoped = scoped.Where(evidence =>
                evidence.FileName.StartsWith(term) ||
                evidence.IntegrityHash.StartsWith(term) ||
                (numericId.HasValue && evidence.Id == numericId.Value));
        }

        if (query.EvidenceType is { } evidenceType)
        {
            scoped = scoped.Where(evidence => evidence.EvidenceType == (EvidenceType)evidenceType);
        }

        var total = await scoped.CountAsync(cancellationToken).ConfigureAwait(false);
        var entities = await scoped
            .OrderByDescending(evidence => evidence.UploadedAtUtc)
            .ThenByDescending(evidence => evidence.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = await MapEvidenceAsync(entities, cancellationToken).ConfigureAwait(false);
        return ServiceResult<PagedResult<EvidenceSummaryResponse>>.Ok(
            new PagedResult<EvidenceSummaryResponse>(items, page.Page, page.PageSize, total));
    }

    public async Task<ServiceResult<EvidenceDetailResponse>> GetAsync(
        int userId,
        int evidenceId,
        CancellationToken cancellationToken)
    {
        var access = await _evidenceAccess
            .FindReadableAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<EvidenceDetailResponse>.Fail(EvidenceErrors.NotFound());
        }

        var summary = await MapEvidenceAsync(access.Evidence, cancellationToken).ConfigureAwait(false);
        var session = await _db.UploadSessions
            .AsNoTracking()
            .Where(candidate => candidate.EvidenceId == evidenceId)
            .OrderByDescending(candidate => candidate.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var custody = await _db.EvidenceCustodyLogs
            .AsNoTracking()
            .Where(entry => entry.EvidenceId == evidenceId)
            .OrderByDescending(entry => entry.Id)
            .Take(5)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var entries = await MapCustodyAsync(custody, cancellationToken).ConfigureAwait(false);

        return ServiceResult<EvidenceDetailResponse>.Ok(
            new EvidenceDetailResponse(
                summary,
                session is null ? null : MapSession(session),
                entries));
    }

    public async Task<ServiceResult<EvidenceSummaryResponse>> VerifyAsync(
        int userId,
        int evidenceId,
        CancellationToken cancellationToken)
    {
        var access = await _evidenceAccess
            .FindWritableAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<EvidenceSummaryResponse>.Fail(EvidenceErrors.NotFound());
        }

        if (!access.CanWrite)
        {
            return ServiceResult<EvidenceSummaryResponse>.Fail(EvidenceErrors.Forbidden());
        }

        if (access.Evidence.RawDumpDeletionOutcome != DeletionOutcome.NotRequested ||
            !_storage.Exists(access.Evidence.StoragePath))
        {
            return ServiceResult<EvidenceSummaryResponse>.Fail(EvidenceErrors.Conflict(
                "Raw dump unavailable.",
                "The raw memory image is no longer available for verification."));
        }

        string computedHash;
        try
        {
            computedHash = await ComputeSha256Async(
                    access.Evidence.StoragePath,
                    access.Evidence.SizeBytes,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return ServiceResult<EvidenceSummaryResponse>.Fail(EvidenceErrors.Unprocessable(
                "Integrity hash could not be computed.",
                "Retry verification."));
        }

        var entity = access.Evidence;
        if (!string.Equals(entity.IntegrityHash, computedHash, StringComparison.OrdinalIgnoreCase))
        {
            entity.EvidenceStatus = EvidenceStatus.Rejected;
            entity.VerifiedAtUtc = null;
            entity.UpdatedAtUtc = _clock.UtcNow.UtcDateTime;
            _custody.Record(
                entity.Id,
                CustodyAction.HashVerified,
                userId,
                computedHash,
                JsonDetails(new { matched = false }));
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return ServiceResult<EvidenceSummaryResponse>.Fail(EvidenceErrors.Unprocessable(
                "Integrity check failed.",
                "The stored hash does not match the current raw dump."));
        }

        var now = _clock.UtcNow.UtcDateTime;
        entity.EvidenceStatus = EvidenceStatus.Verified;
        entity.VerifiedAtUtc = now;
        entity.UpdatedAtUtc = now;

        _custody.Record(
            entity.Id,
            CustodyAction.HashVerified,
            userId,
            computedHash,
            JsonDetails(new { matched = true }));
        _audit.Record(
            AuditAction.EvidenceVerified,
            access.CaseAccess.Case.WorkspaceId,
            userId,
            EvidenceEntityType,
            entity.Id.ToString(CultureInfo.InvariantCulture),
            new { matched = true });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ServiceResult<EvidenceSummaryResponse>.Ok(
            await MapEvidenceAsync(entity, cancellationToken).ConfigureAwait(false));
    }

    public async Task<ServiceResult<EvidenceDownload>> DownloadAsync(
        int userId,
        int evidenceId,
        CancellationToken cancellationToken)
    {
        var access = await _evidenceAccess
            .FindReadableAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<EvidenceDownload>.Fail(EvidenceErrors.NotFound());
        }

        var evidence = access.Evidence;
        if (evidence.EvidenceStatus is EvidenceStatus.Deleted or EvidenceStatus.Rejected or EvidenceStatus.Failed ||
            evidence.RawDumpDeletionOutcome != DeletionOutcome.NotRequested ||
            !_storage.Exists(evidence.StoragePath))
        {
            return ServiceResult<EvidenceDownload>.Fail(EvidenceErrors.Conflict(
                "Raw dump unavailable.",
                "The raw memory image is not available for download."));
        }

        Stream stream;
        try
        {
            stream = await _storage.OpenReadAsync(evidence.StoragePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return ServiceResult<EvidenceDownload>.Fail(EvidenceErrors.Conflict(
                "Raw dump unavailable.",
                "The raw memory image could not be opened."));
        }

        _custody.Record(
            evidence.Id,
            CustodyAction.Downloaded,
            userId,
            NormalizeHash(evidence.IntegrityHash),
            JsonDetails(new { sizeBytes = evidence.SizeBytes }));
        _audit.Record(
            AuditAction.EvidenceDownloaded,
            access.CaseAccess.Case.WorkspaceId,
            userId,
            EvidenceEntityType,
            evidence.Id.ToString(CultureInfo.InvariantCulture));

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return ServiceResult<EvidenceDownload>.Ok(
            new EvidenceDownload(stream, evidence.FileName, ContentType));
    }

    public async Task<ServiceResult<EvidenceCustodyPageResponse>> GetCustodyAsync(
        int userId,
        int evidenceId,
        EvidenceCustodyQuery query,
        CancellationToken cancellationToken)
    {
        var access = await _evidenceAccess
            .FindReadableAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<EvidenceCustodyPageResponse>.Fail(EvidenceErrors.NotFound());
        }

        var page = new PageRequest { Page = query.Page, PageSize = query.PageSize }.Normalized();
        var source = _db.EvidenceCustodyLogs
            .AsNoTracking()
            .Where(entry => entry.EvidenceId == evidenceId);

        var total = await source.CountAsync(cancellationToken).ConfigureAwait(false);
        var entries = await source
            .OrderByDescending(entry => entry.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = await MapCustodyAsync(entries, cancellationToken).ConfigureAwait(false);
        var totalPages = total == 0 ? 0 : (int)((total + page.PageSize - 1) / page.PageSize);

        return ServiceResult<EvidenceCustodyPageResponse>.Ok(
            new EvidenceCustodyPageResponse(items, page.Page, page.PageSize, total, totalPages, page.Page < totalPages));
    }

    /// <summary>Soft-deletes evidence metadata. It deliberately does not delete a raw dump that an
    /// analysis may still need; that action is explicit and recorded separately.</summary>
    public async Task<ServiceResult<EvidenceSummaryResponse>> DeleteAsync(
        int userId,
        int evidenceId,
        CancellationToken cancellationToken)
    {
        var access = await _evidenceAccess
            .FindWritableAsync(userId, evidenceId, cancellationToken)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<EvidenceSummaryResponse>.Fail(EvidenceErrors.NotFound());
        }

        if (!access.CanWrite)
        {
            return ServiceResult<EvidenceSummaryResponse>.Fail(EvidenceErrors.Forbidden());
        }

        var now = _clock.UtcNow.UtcDateTime;
        access.Evidence.IsDeleted = true;
        access.Evidence.DeletedAtUtc = now;
        access.Evidence.EvidenceStatus = EvidenceStatus.Deleted;
        access.Evidence.UpdatedAtUtc = now;

        _custody.Record(
            evidenceId,
            CustodyAction.Deleted,
            userId,
            NormalizeHash(access.Evidence.IntegrityHash),
            JsonDetails(new { softDelete = true }));
        _audit.Record(
            AuditAction.EvidenceDeleted,
            access.CaseAccess.Case.WorkspaceId,
            userId,
            EvidenceEntityType,
            evidenceId.ToString(CultureInfo.InvariantCulture),
            new { softDelete = true });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<EvidenceSummaryResponse>.Ok(
            await MapEvidenceAsync(access.Evidence, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Explicit raw-dump deletion. The same service is called from the analysis <c>finally</c>
    /// path in Phase 6 and by the sweep worker, so all three record identical outcomes.</summary>
    public async Task<ServiceResult<RawDumpDeletionResponse>> DeleteRawDumpAsync(
        int userId,
        int evidenceId,
        RawDumpDeletionService deletion,
        CancellationToken cancellationToken)
    {
        var access = await _evidenceAccess
            .FindWritableAsync(userId, evidenceId, cancellationToken, includeDeleted: true)
            .ConfigureAwait(false);

        if (access is null)
        {
            return ServiceResult<RawDumpDeletionResponse>.Fail(EvidenceErrors.NotFound());
        }

        if (!access.CanWrite)
        {
            return ServiceResult<RawDumpDeletionResponse>.Fail(EvidenceErrors.Forbidden());
        }

        var attempt = await deletion
            .DeleteAsync(evidenceId, null, "ManualRequest", userId, cancellationToken)
            .ConfigureAwait(false);

        return ServiceResult<RawDumpDeletionResponse>.Ok(new RawDumpDeletionResponse(
            evidenceId,
            null,
            (int)attempt.Outcome,
            attempt.Method,
            attempt.Verification,
            attempt.DeletedAtUtc,
            attempt.Changed));
    }

    private async Task<ServiceResult<UploadCompleteResponse>> RejectUploadAsync(
        UploadSession session,
        Evidence evidence,
        string reason,
        int workspaceId,
        int userId,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;
        session.UploadSessionStatus = UploadSessionStatus.Rejected;
        session.FailureReason = reason;
        session.LastActivityAtUtc = now;

        evidence.EvidenceStatus = EvidenceStatus.Rejected;
        evidence.UpdatedAtUtc = now;

        try
        {
            await _storage.DeleteAsync(evidence.StoragePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            EvidenceLog.RejectedCleanupFailed(_logger, session.Id);
        }

        _audit.Record(
            AuditAction.EvidenceUploaded,
            workspaceId,
            userId,
            EvidenceEntityType,
            evidence.Id.ToString(CultureInfo.InvariantCulture),
            new { rejected = true, reason });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ServiceResult<UploadCompleteResponse>.Fail(EvidenceErrors.Unprocessable(
            "Upload rejected.",
            reason));
    }

    private async Task<string> ComputeSha256Async(
        string storagePath,
        long expectedLength,
        CancellationToken cancellationToken)
    {
        await using var stream = await _storage.OpenReadAsync(storagePath, cancellationToken).ConfigureAwait(false);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        long total = 0;

        try
        {
            while (true)
            {
                var read = await stream
                    .ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, BufferSize)), cancellationToken)
                    .ConfigureAwait(false);

                if (read == 0)
                {
                    break;
                }

                total += read;
                if (total > expectedLength)
                {
                    throw new InvalidDataException("The stored file is larger than the declared upload.");
                }

                hash.AppendData(buffer, 0, read);
            }

            if (total != expectedLength)
            {
                throw new InvalidDataException("The stored file is smaller than the declared upload.");
            }

            return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task CopyExactAsync(
        Stream source,
        Stream destination,
        long expectedLength,
        CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            var remaining = expectedLength;
            while (remaining > 0)
            {
                var toRead = (int)Math.Min(buffer.Length, remaining);
                var read = await source
                    .ReadAsync(buffer.AsMemory(0, toRead), cancellationToken)
                    .ConfigureAwait(false);

                if (read == 0)
                {
                    throw new InvalidDataException("The chunk ended before its declared length.");
                }

                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                remaining -= read;
            }

            var extra = await source.ReadAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
            if (extra != 0)
            {
                throw new InvalidDataException("The chunk contains more bytes than its declared length.");
            }

            await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private async Task RollbackChunkAsync(
        string storagePath,
        bool existed,
        long previousLength,
        CancellationToken cancellationToken)
    {
        try
        {
            if (existed)
            {
                await _storage.TruncateAsync(storagePath, previousLength, cancellationToken).ConfigureAwait(false);
            }
            else if (_storage.Exists(storagePath))
            {
                await _storage.DeleteAsync(storagePath, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            EvidenceLog.RollbackFailed(_logger);
        }
    }

    private static long ExpectedChunkLength(UploadSession session, int index)
    {
        if (index < 0 || index >= session.TotalChunks)
        {
            return -1;
        }

        return index == session.TotalChunks - 1
            ? session.TotalBytes - (long)session.ChunkSizeBytes * (session.TotalChunks - 1)
            : session.ChunkSizeBytes;
    }

    private static int[] ParseChunks(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<int[]>(json)?.Distinct().OrderBy(index => index).ToArray() ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static UploadSessionResponse MapSession(UploadSession session) =>
        new(
            session.Id,
            session.EvidenceId,
            (int)session.UploadSessionStatus,
            session.ChunkSizeBytes,
            session.TotalChunks,
            session.TotalBytes,
            session.ReceivedBytes,
            ParseChunks(session.ReceivedChunksJson),
            session.ExpiresAtUtc,
            session.CreatedAtUtc,
            session.LastActivityAtUtc,
            session.CompletedAtUtc,
            session.FailureReason);

    private async Task<EvidenceSummaryResponse> MapEvidenceAsync(
        Evidence evidence,
        CancellationToken cancellationToken) =>
        (await MapEvidenceAsync(new List<Evidence> { evidence }, cancellationToken).ConfigureAwait(false))[0];

    private async Task<IReadOnlyList<EvidenceSummaryResponse>> MapEvidenceAsync(
        List<Evidence> entities,
        CancellationToken cancellationToken)
    {
        if (entities.Count == 0)
        {
            return [];
        }

        var uploaderIds = entities.Select(evidence => evidence.UploadedByUserId).Distinct().ToArray();
        var names = await _db.Users
            .AsNoTracking()
            .Where(user => uploaderIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
            .ConfigureAwait(false);

        return entities
            .Select(evidence =>
            {
                var canHaveRawDump = evidence.EvidenceStatus is not
                    (EvidenceStatus.Deleted or EvidenceStatus.Rejected or EvidenceStatus.Failed);
                var rawDumpAvailable = canHaveRawDump &&
                    evidence.RawDumpDeletionOutcome == DeletionOutcome.NotRequested &&
                    _storage.Exists(evidence.StoragePath);

                return new EvidenceSummaryResponse(
                    evidence.Id,
                    evidence.CaseId,
                    evidence.FileName,
                    evidence.Description,
                    (int)evidence.EvidenceType,
                    (int)evidence.EvidenceStatus,
                    evidence.SizeBytes,
                    string.IsNullOrEmpty(evidence.IntegrityHash) ? null : evidence.IntegrityHash,
                    evidence.HashAlgorithm,
                    evidence.UploadedAtUtc,
                    evidence.VerifiedAtUtc,
                    (int)evidence.RawDumpDeletionOutcome,
                    evidence.RawDumpDeletedAtUtc,
                    evidence.RawDumpDeletionMethod,
                    evidence.RawDumpDeletionVerification,
                    rawDumpAvailable,
                    evidence.UploadedByUserId,
                    names.GetValueOrDefault(evidence.UploadedByUserId, string.Empty),
                    evidence.CreatedAtUtc,
                    evidence.UpdatedAtUtc);
            })
            .ToArray();
    }

    private async Task<IReadOnlyList<EvidenceCustodyEntryResponse>> MapCustodyAsync(
        List<EvidenceCustodyLog> entries,
        CancellationToken cancellationToken)
    {
        if (entries.Count == 0)
        {
            return [];
        }

        var userIds = entries
            .Where(entry => entry.PerformedByUserId.HasValue)
            .Select(entry => entry.PerformedByUserId!.Value)
            .Distinct()
            .ToArray();

        var names = userIds.Length == 0
            ? new Dictionary<int, string>()
            : await _db.Users
                .AsNoTracking()
                .Where(user => userIds.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken)
                .ConfigureAwait(false);

        return entries
            .Select(entry => new EvidenceCustodyEntryResponse(
                entry.Id,
                (int)entry.CustodyAction,
                entry.PerformedByUserId,
                entry.PerformedByUserId is { } userId
                    ? names.GetValueOrDefault(userId, string.Empty)
                    : null,
                entry.EvidenceHash,
                entry.Details,
                entry.CreatedAtUtc))
            .ToArray();
    }

    private static string? NormalizeHash(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Length != 64 ? null : value.ToLowerInvariant();

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string JsonDetails(object details) => JsonSerializer.Serialize(details);

    private static string JsonDetails(string reason) =>
        JsonSerializer.Serialize(new { reason });
}

internal static class EvidenceErrors
{
    internal static ServiceError NotFound() => new(
        StatusCodes.Status404NotFound,
        "Evidence not found.",
        "The evidence does not exist or you do not have access to it.");

    internal static ServiceError Forbidden() => new(
        StatusCodes.Status403Forbidden,
        "Insufficient permissions.",
        "You may not change this evidence.");

    internal static ServiceError Conflict(string title, string detail) =>
        new(StatusCodes.Status409Conflict, title, detail);

    internal static ServiceError Unprocessable(string title, string detail) =>
        new(StatusCodes.Status422UnprocessableEntity, title, detail);
}
