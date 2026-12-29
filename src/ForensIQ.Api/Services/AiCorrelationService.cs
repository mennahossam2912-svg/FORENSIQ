using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Configuration;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Integrations;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ForensIQ.Api.Services;

public sealed record AiSubmissionResult(
    AiCorrelationResponse? Response,
    bool UsedCachedResponse,
    bool Rejected,
    string? FailureCategory,
    long? OutboxRequestId);

/// <summary>
/// Durable, exactly-once wrapper around the single logical AI correlation submission. The outbox row
/// is written before the provider call; ambiguous outcomes are recorded once and never resubmitted.
/// </summary>
public sealed class AiCorrelationService
{
    public const string ContractVersion = "forensiq.ai.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private static readonly HashSet<string> AllowedIndicators =
    [
        "encoded-command", "hidden-process", "unsigned-module", "unusual-listening-port",
        "registry-autostart", "known-suspicious-service", "unexpected-driver", "other-reviewed",
    ];

    private readonly AppDbContext _db;
    private readonly IAiCorrelationProvider _provider;
    private readonly IOptions<IntegrationsOptions> _options;
    private readonly AuditService _audit;
    private readonly IClock _clock;

    public AiCorrelationService(
        AppDbContext db,
        IAiCorrelationProvider provider,
        IOptions<IntegrationsOptions> options,
        AuditService audit,
        IClock clock)
    {
        _db = db;
        _provider = provider;
        _options = options;
        _audit = audit;
        _clock = clock;
    }

    internal async Task<AiSubmissionResult> SubmitAsync(
        AnalysisRun run,
        int caseId,
        NormalizedDocument document,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(document);

        var existing = await _db.AiOutboxRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.AnalysisRunId == run.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return await ResolveExistingAsync(run, existing, document, cancellationToken).ConfigureAwait(false);
        }

        var integration = _options.Value.Ai;
        var request = new AiCorrelationRequest(
            SchemaVersion: ContractVersion,
            CorrelationId: run.CorrelationId ?? string.Empty,
            AnalysisRunId: run.Id,
            EvidenceId: run.EvidenceId,
            CaseId: caseId,
            NormalizedSchemaVersion: NormalizationService.SchemaVersion,
            Model: integration.Model,
            Artifacts: document.Artifacts
                .Select(artifact => new AiArtifactInput(
                    artifact.StableId,
                    Enum.Parse<NormalizedArtifactType>(artifact.ArtifactType),
                    artifact.Name,
                    artifact.IsSuspicious,
                    artifact.Indicators,
                    artifact.Data))
                .ToArray());

        var requestJson = SerializeRequest(request);
        var requestHash = Hash(requestJson);
        var now = _clock.UtcNow.UtcDateTime;
        var outbox = new AiOutboxRequest
        {
            AnalysisRunId = run.Id,
            IdempotencyKey = $"analysis-run:{run.Id}:{ContractVersion}",
            AiOutboxStatus = AiOutboxStatus.InFlight,
            AttemptCount = 1,
            ContractVersion = ContractVersion,
            RequestHash = requestHash,
            RequestJson = requestJson,
            LeaseOwner = integration.Provider,
            NextAttemptAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };

        _db.AiOutboxRequests.Add(outbox);

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            _db.Entry(outbox).State = EntityState.Detached;
            var claimed = await _db.AiOutboxRequests
                .AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.AnalysisRunId == run.Id, cancellationToken)
                .ConfigureAwait(false);

            return claimed is null
                ? Reject("OutboxConflict", null)
                : await ResolveExistingAsync(run, claimed, document, cancellationToken).ConfigureAwait(false);
        }

        await RecordSubmissionAuditAsync(
            run,
            caseId,
            outbox.Id,
            integration.Provider,
            integration.Model,
            "submitted",
            cancellationToken).ConfigureAwait(false);

        if (!TryValidateRequest(request))
        {
            return await RejectAndPersistAsync(outbox, run, caseId, "InvalidRequest", cancellationToken).ConfigureAwait(false);
        }

        AiCorrelationResponse response;
        try
        {
            response = await _provider.SubmitAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            var category = exception is OperationCanceledException ? "Cancelled" : "ProviderError";
            return await RejectAndPersistAsync(outbox, run, caseId, category, cancellationToken).ConfigureAwait(false);
        }

        var stableIds = document.Artifacts
            .Select(artifact => artifact.StableId)
            .ToHashSet(StringComparer.Ordinal);

        if (!AiResponseValidator.TryValidate(response, request, stableIds, out var validated, out var failureCategory))
        {
            return await RejectAndPersistAsync(outbox, run, caseId, failureCategory, cancellationToken).ConfigureAwait(false);
        }

        var responseJson = SerializeResponse(validated!);
        outbox.ResponseJson = responseJson;
        outbox.ResponseHash = Hash(responseJson);
        outbox.AiOutboxStatus = AiOutboxStatus.Completed;
        outbox.LastError = null;
        outbox.LeaseOwner = null;
        outbox.LeaseExpiresAtUtc = null;
        outbox.CompletedAtUtc = _clock.UtcNow.UtcDateTime;
        outbox.UpdatedAtUtc = outbox.CompletedAtUtc.Value;
        await _db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        await RecordSubmissionAuditAsync(
            run,
            caseId,
            outbox.Id,
            integration.Provider,
            integration.Model,
            "completed",
            CancellationToken.None).ConfigureAwait(false);

        return new AiSubmissionResult(validated, false, false, null, outbox.Id);
    }

    private Task<AiSubmissionResult> ResolveExistingAsync(
        AnalysisRun run,
        AiOutboxRequest outbox,
        NormalizedDocument document,
        CancellationToken cancellationToken)
    {
        if (outbox.AiOutboxStatus != AiOutboxStatus.Completed || outbox.ResponseJson is null)
        {
            return Task.FromResult(Reject(
                outbox.AiOutboxStatus == AiOutboxStatus.Failed ? "ProviderError" : "AmbiguousOutcome",
                outbox.Id));
        }

        var stableIds = document.Artifacts
            .Select(artifact => artifact.StableId)
            .ToHashSet(StringComparer.Ordinal);

        var request = new AiCorrelationRequest(
            ContractVersion,
            run.CorrelationId ?? string.Empty,
            outbox.AnalysisRunId,
            document.EvidenceId,
            0,
            NormalizationService.SchemaVersion,
            _options.Value.Ai.Model,
            []);

        if (!AiResponseValidator.TryParse(outbox.ResponseJson, request, stableIds, out var response))
        {
            return Task.FromResult(Reject("InvalidCachedResponse", outbox.Id));
        }

        return Task.FromResult(new AiSubmissionResult(response, true, false, null, outbox.Id));
    }

    private async Task<AiSubmissionResult> RejectAndPersistAsync(
        AiOutboxRequest outbox,
        AnalysisRun run,
        int caseId,
        string category,
        CancellationToken cancellationToken)
    {
        outbox.AiOutboxStatus = AiOutboxStatus.Failed;
        outbox.LastError = category.Length <= 100 ? category : category[..100];
        outbox.LeaseOwner = null;
        outbox.LeaseExpiresAtUtc = null;
        outbox.UpdatedAtUtc = _clock.UtcNow.UtcDateTime;

        try
        {
            await _db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            await RecordSubmissionAuditAsync(
                run,
                caseId,
                outbox.Id,
                _options.Value.Ai.Provider,
                _options.Value.Ai.Model,
                "failed",
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // The one attempt is already recorded; a secondary persistence failure must not cause a retry.
        }

        return Reject(category, outbox.Id);
    }

    private static AiSubmissionResult Reject(string category, long? outboxRequestId) =>
        new(null, false, true, category, outboxRequestId);

    private async Task RecordSubmissionAuditAsync(
        AnalysisRun run,
        int caseId,
        long outboxId,
        string provider,
        string model,
        string outcome,
        CancellationToken cancellationToken)
    {
        var workspaceId = await (
                from @case in _db.Cases.AsNoTracking()
                where @case.Id == caseId
                select (int?)@case.WorkspaceId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        _audit.Record(
            AuditAction.AiCorrelationSubmitted,
            workspaceId,
            run.InitiatedByUserId,
            "AiOutboxRequest",
            outboxId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new { outcome, provider, model, correlationId = run.CorrelationId });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static bool TryValidateRequest(AiCorrelationRequest request)
    {
        if (request.Artifacts.Count > 10_000 ||
            request.CorrelationId.Length is 0 or > 100 ||
            request.Model.Length is 0 or > 100)
        {
            return false;
        }

        foreach (var artifact in request.Artifacts)
        {
            if (artifact.StableId.Length is 0 or > 100 ||
                artifact.Name.Length is 0 or > 300 ||
                artifact.Indicators.Count > 20 ||
                artifact.Data.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var indicator in artifact.Indicators)
            {
                if (!AllowedIndicators.Contains(indicator))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static string SerializeRequest(AiCorrelationRequest request) =>
        JsonSerializer.Serialize(
            new
            {
                schemaVersion = request.SchemaVersion,
                correlationId = request.CorrelationId,
                analysisRunId = request.AnalysisRunId,
                evidenceId = request.EvidenceId,
                caseId = request.CaseId,
                normalizedSchemaVersion = request.NormalizedSchemaVersion,
                model = request.Model,
                artifacts = request.Artifacts
                    .Select(artifact => new
                    {
                        stableId = artifact.StableId,
                        artifactType = artifact.ArtifactType,
                        name = artifact.Name,
                        isSuspicious = artifact.IsSuspicious,
                        indicators = artifact.Indicators,
                        data = artifact.Data,
                    })
                    .ToArray(),
            },
            JsonOptions);

    private static string SerializeResponse(AiCorrelationResponse response) =>
        JsonSerializer.Serialize(
            new
            {
                schemaVersion = response.SchemaVersion,
                correlationId = response.CorrelationId,
                model = response.Model,
                summary = response.Summary,
                findings = response.Findings
                    .Select(finding => new
                    {
                        localId = finding.LocalId,
                        title = finding.Title,
                        description = finding.Description,
                        category = finding.Category,
                        severity = finding.Severity,
                        confidence = finding.Confidence,
                        attackTechniqueId = finding.AttackTechniqueId,
                        attackTactic = finding.AttackTactic,
                        evidenceReferences = finding.EvidenceReferences,
                    })
                    .ToArray(),
            },
            JsonOptions);

    private static string Hash(string json) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}

internal static class AiResponseValidator
{
    private static readonly HashSet<string> RootProperties =
        ["schemaVersion", "correlationId", "model", "summary", "findings"];

    private static readonly HashSet<string> FindingProperties =
    [
        "localId", "title", "description", "category", "severity", "confidence",
        "attackTechniqueId", "attackTactic", "evidenceReferences",
    ];

    private static readonly HashSet<string> Severities = ["Low", "Medium", "High", "Critical"];

    internal static bool TryValidate(
        AiCorrelationResponse response,
        AiCorrelationRequest request,
        HashSet<string> stableIds,
        out AiCorrelationResponse? validated,
        out string failureCategory)
    {
        validated = null;
        if (!string.Equals(response.SchemaVersion, AiCorrelationService.ContractVersion, StringComparison.Ordinal) ||
            !string.Equals(response.CorrelationId, request.CorrelationId, StringComparison.Ordinal) ||
            response.Model.Length is 0 or > 100 ||
            response.Summary.Length is 0 or > 2000 ||
            response.Findings.Count > 50)
        {
            failureCategory = "InvalidResponse";
            return false;
        }

        if (!TryValidateFindings(response.Findings, stableIds))
        {
            failureCategory = "InvalidFinding";
            return false;
        }

        validated = response;
        failureCategory = string.Empty;
        return true;
    }

    internal static bool TryParse(
        string json,
        AiCorrelationRequest request,
        HashSet<string> stableIds,
        out AiCorrelationResponse? response)
    {
        response = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!TryMap(document.RootElement, out var mapped) || mapped is null)
            {
                return false;
            }

            return TryValidate(mapped, request, stableIds, out response, out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryValidateFindings(
        IReadOnlyList<AiFindingSuggestion> findings,
        HashSet<string> stableIds)
    {
        var localIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var finding in findings)
        {
            if (finding.LocalId.Length is 0 or > 100 ||
                finding.Title.Length is 0 or > 300 ||
                finding.Description.Length is 0 or > 4000 ||
                finding.Category.Length is 0 or > 100 ||
                !Severities.Contains(finding.Severity) ||
                finding.Confidence is < 0 or > 1 ||
                finding.EvidenceReferences.Count is 0 or > 20 ||
                !localIds.Add(finding.LocalId) ||
                (finding.AttackTechniqueId?.Length ?? 0) > 20 ||
                (finding.AttackTactic?.Length ?? 0) > 100)
            {
                return false;
            }

            var references = new HashSet<string>(StringComparer.Ordinal);
            foreach (var reference in finding.EvidenceReferences)
            {
                const string prefix = "artifact:";
                if (!reference.StartsWith(prefix, StringComparison.Ordinal) ||
                    !references.Add(reference) ||
                    !stableIds.Contains(reference[prefix.Length..]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool TryMap(JsonElement root, out AiCorrelationResponse? response)
    {
        response = null;
        if (root.ValueKind != JsonValueKind.Object || !HasExactProperties(root, RootProperties))
        {
            return false;
        }

        var schemaVersion = ReadString(root, "schemaVersion", 100);
        var correlationId = ReadString(root, "correlationId", 100);
        var model = ReadString(root, "model", 100);
        var summary = ReadString(root, "summary", 2000);
        var findingsElement = root.GetProperty("findings");
        if (schemaVersion is null || correlationId is null || model is null || summary is null ||
            findingsElement.ValueKind != JsonValueKind.Array || findingsElement.GetArrayLength() > 50)
        {
            return false;
        }

        var findings = new List<AiFindingSuggestion>();
        foreach (var element in findingsElement.EnumerateArray())
        {
            if (!TryMapFinding(element, out var finding) || finding is null)
            {
                return false;
            }

            findings.Add(finding);
        }

        response = new AiCorrelationResponse(
            schemaVersion, correlationId, model, summary, findings);
        return true;
    }

    private static bool TryMapFinding(JsonElement element, out AiFindingSuggestion? finding)
    {
        finding = null;
        if (element.ValueKind != JsonValueKind.Object || !HasExactProperties(element, FindingProperties))
        {
            return false;
        }

        var localId = ReadString(element, "localId", 100);
        var title = ReadString(element, "title", 300);
        var description = ReadString(element, "description", 4000);
        var category = ReadString(element, "category", 100);
        var severity = ReadString(element, "severity", 32);
        var confidenceElement = element.GetProperty("confidence");
        if (localId is null || title is null || description is null || category is null || severity is null ||
            confidenceElement.ValueKind != JsonValueKind.Number ||
            !confidenceElement.TryGetDecimal(out var confidence))
        {
            return false;
        }

        var referencesElement = element.GetProperty("evidenceReferences");
        if (referencesElement.ValueKind != JsonValueKind.Array || referencesElement.GetArrayLength() is 0 or > 20)
        {
            return false;
        }

        var references = new List<string>();
        foreach (var reference in referencesElement.EnumerateArray())
        {
            if (reference.ValueKind != JsonValueKind.String || (reference.GetString()?.Length ?? 0) > 200)
            {
                return false;
            }

            references.Add(reference.GetString()!);
        }

        finding = new AiFindingSuggestion(
            localId,
            title,
            description,
            category,
            severity,
            confidence,
            ReadOptionalString(element, "attackTechniqueId", 20),
            ReadOptionalString(element, "attackTactic", 100),
            references);
        return true;
    }

    private static bool HasExactProperties(JsonElement element, HashSet<string> allowed)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name))
            {
                return false;
            }
        }

        return true;
    }

    private static string? ReadString(JsonElement parent, string name, int maxLength)
    {
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var value = element.GetString();
        return string.IsNullOrEmpty(value) || value.Length > maxLength ? null : value;
    }

    private static string? ReadOptionalString(JsonElement parent, string name, int maxLength)
    {
        if (!parent.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return element.ValueKind == JsonValueKind.String && (element.GetString()?.Length ?? 0) <= maxLength
            ? element.GetString()
            : null;
    }
}
