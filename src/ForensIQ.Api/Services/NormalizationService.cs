using System.Text.Json;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Core.Integrations;
using ForensIQ.Core.Storage;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

internal sealed record NormalizedPluginRecord(
    string Name,
    string Version,
    string Status,
    int? ExitCode,
    int RowCount,
    string? Error);

internal sealed record NormalizedArtifactRecord(
    string StableId,
    string ArtifactType,
    string Name,
    DateTime? OccurredAtUtc,
    bool IsSuspicious,
    IReadOnlyList<string> Indicators,
    JsonElement Data);

internal sealed record NormalizedDocument(
    string SchemaVersion,
    int AnalysisRunId,
    int EvidenceId,
    string CorrelationId,
    DateTime GeneratedAtUtc,
    IReadOnlyList<NormalizedPluginRecord> Plugins,
    IReadOnlyList<NormalizedArtifactRecord> Artifacts);

/// <summary>
/// Converts one Volatility attempt into the retained forensiq.normalized.v1 document and indexed
/// artifact rows. Downstream retries load the retained document instead of re-running Volatility.
/// </summary>
public sealed class NormalizationService
{
    public const string SchemaVersion = "forensiq.normalized.v1";

    private const string VolatilitySchemaVersion = "forensiq.volatility.mock.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private readonly AppDbContext _db;
    private readonly IEvidenceStorage _storage;
    private readonly IClock _clock;

    public NormalizationService(AppDbContext db, IEvidenceStorage storage, IClock clock)
    {
        _db = db;
        _storage = storage;
        _clock = clock;
    }

    internal async Task<NormalizedDocument> NormalizeAsync(
        AnalysisRun run,
        VolatilityRunResult? volatilityResult,
        CancellationToken cancellationToken)
    {
        var document = volatilityResult is not null
            ? await NormalizeFreshAsync(run, volatilityResult, cancellationToken).ConfigureAwait(false)
            : await LoadRetainedAsync(run, cancellationToken).ConfigureAwait(false);

        var json = JsonSerializer.Serialize(document, JsonOptions);
        using (var parsed = JsonDocument.Parse(json))
        {
            NormalizedDocumentValidator.Validate(parsed.RootElement, run);
        }

        var relativePath = $"analysis/{run.Id}/normalized-{Guid.NewGuid():N}.json";
        var (sha256, sizeBytes) = await AnalysisOutputStore
            .WriteJsonAsync(_storage, relativePath, json, cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.UtcNow.UtcDateTime;
        _db.AnalysisOutputs.Add(new AnalysisOutput
        {
            AnalysisRunId = run.Id,
            OutputFormat = AnalysisOutputFormat.NormalizedV1,
            SchemaVersion = SchemaVersion,
            StoragePath = relativePath,
            Sha256 = sha256,
            SizeBytes = sizeBytes,
            IsRetained = true,
            GeneratedAtUtc = now,
            CreatedAtUtc = now,
        });

        await PersistArtifactsAsync(run.Id, document, cancellationToken).ConfigureAwait(false);
        return document;
    }

    private async Task<NormalizedDocument> NormalizeFreshAsync(
        AnalysisRun run,
        VolatilityRunResult result,
        CancellationToken cancellationToken)
    {
        using (var parsed = JsonDocument.Parse(result.RawJson))
        {
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("Volatility output must be a JSON object.");
            }
        }

        var volatilityPath = $"analysis/{run.Id}/volatility.json";
        var (volatilitySha, volatilitySize) = await AnalysisOutputStore
            .WriteJsonAsync(_storage, volatilityPath, result.RawJson, cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.UtcNow.UtcDateTime;
        _db.AnalysisOutputs.Add(new AnalysisOutput
        {
            AnalysisRunId = run.Id,
            OutputFormat = AnalysisOutputFormat.VolatilityJson,
            SchemaVersion = VolatilitySchemaVersion,
            StoragePath = volatilityPath,
            Sha256 = volatilitySha,
            SizeBytes = volatilitySize,
            IsRetained = true,
            GeneratedAtUtc = now,
            CreatedAtUtc = now,
        });

        var artifacts = new List<NormalizedArtifactRecord>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var plugin in result.Plugins)
        {
            foreach (var artifact in plugin.Artifacts)
            {
                if (!seen.Add(artifact.StableId))
                {
                    throw new InvalidOperationException("Duplicate normalized artifact stable id.");
                }

                using var data = JsonDocument.Parse(artifact.DataJson);
                artifacts.Add(new NormalizedArtifactRecord(
                    artifact.StableId,
                    artifact.ArtifactType.ToString(),
                    artifact.Name,
                    artifact.OccurredAtUtc,
                    artifact.IsSuspicious,
                    artifact.Indicators,
                    data.RootElement.Clone()));
            }
        }

        var plugins = result.Plugins
            .Select(plugin => new NormalizedPluginRecord(
                plugin.PluginName,
                plugin.PluginVersion,
                plugin.Status == PluginRunStatus.Completed ? "Completed"
                : plugin.Status == PluginRunStatus.Failed ? "Failed"
                : plugin.Status == PluginRunStatus.TimedOut ? "TimedOut"
                : "Skipped",
                plugin.ExitCode,
                plugin.RowCount,
                plugin.ErrorMessage))
            .ToArray();

        return new NormalizedDocument(
            SchemaVersion,
            run.Id,
            run.EvidenceId,
            run.CorrelationId ?? string.Empty,
            now,
            plugins,
            artifacts);
    }

    private async Task<NormalizedDocument> LoadRetainedAsync(
        AnalysisRun run,
        CancellationToken cancellationToken)
    {
        var output = await _db.AnalysisOutputs
            .AsNoTracking()
            .Where(candidate => candidate.AnalysisRunId == run.Id &&
                                candidate.OutputFormat == AnalysisOutputFormat.NormalizedV1 &&
                                candidate.IsRetained)
            .OrderByDescending(candidate => candidate.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (output is null)
        {
            throw new InvalidOperationException("No retained normalized output is available for retry.");
        }

        var json = await AnalysisOutputStore
            .ReadJsonAsync(_storage, output.StoragePath, cancellationToken)
            .ConfigureAwait(false);

        using var parsed = JsonDocument.Parse(json);
        NormalizedDocumentValidator.Validate(parsed.RootElement, run);
        return NormalizedDocumentValidator.ToDocument(parsed.RootElement);
    }

    private async Task PersistArtifactsAsync(
        int runId,
        NormalizedDocument document,
        CancellationToken cancellationToken)
    {
        await _db.NormalizedArtifacts
            .Where(candidate => candidate.AnalysisRunId == runId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.UtcNow.UtcDateTime;
        var rows = document.Artifacts
            .Select(artifact => new NormalizedArtifact
            {
                AnalysisRunId = runId,
                StableId = artifact.StableId,
                ArtifactType = Enum.Parse<NormalizedArtifactType>(artifact.ArtifactType),
                Name = artifact.Name,
                OccurredAtUtc = artifact.OccurredAtUtc,
                DataJson = JsonSerializer.Serialize(
                    new { indicators = artifact.Indicators, data = artifact.Data },
                    JsonOptions),
                IsSuspicious = artifact.IsSuspicious,
                CreatedAtUtc = now,
            })
            .ToArray();

        _db.NormalizedArtifacts.AddRange(rows);
    }
}

/// <summary>
/// Constrained System.Text.Json validation of schemas/forensiq.normalized.v1.json. Values are never
/// included in error messages because forensic strings are untrusted.
/// </summary>
internal static class NormalizedDocumentValidator
{
    private static readonly HashSet<string> RootProperties =
    [
        "schemaVersion", "analysisRunId", "evidenceId", "correlationId", "generatedAtUtc",
        "plugins", "artifacts",
    ];

    private static readonly HashSet<string> PluginProperties =
    [
        "name", "version", "status", "exitCode", "rowCount", "error",
    ];

    private static readonly HashSet<string> ArtifactProperties =
    [
        "stableId", "artifactType", "name", "occurredAtUtc", "isSuspicious", "indicators", "data",
    ];

    private static readonly HashSet<string> PluginStatuses =
    [
        "Completed", "Failed", "Skipped", "TimedOut",
    ];

    private static readonly HashSet<string> ArtifactTypes =
        Enum.GetNames<NormalizedArtifactType>().ToHashSet(StringComparer.Ordinal);

    private static readonly HashSet<string> AllowedIndicators =
    [
        "encoded-command", "hidden-process", "unsigned-module", "unusual-listening-port",
        "registry-autostart", "known-suspicious-service", "unexpected-driver", "other-reviewed",
    ];

    internal static void Validate(JsonElement root, AnalysisRun run)
    {
        RequireObject(root, "normalized document");
        EnsureProperties(root, RootProperties, "normalized document");

        RequireEqualString(root, "schemaVersion", NormalizationService.SchemaVersion, "schemaVersion");
        RequireEqualInt(root, "analysisRunId", run.Id, "analysisRunId");
        RequireEqualInt(root, "evidenceId", run.EvidenceId, "evidenceId");
        RequireEqualString(root, "correlationId", run.CorrelationId ?? string.Empty, "correlationId");
        RequireDateTime(root.GetProperty("generatedAtUtc"), "generatedAtUtc");

        var plugins = RequireArray(root, "plugins");
        if (plugins.GetArrayLength() > 100)
        {
            throw new InvalidOperationException("Normalized document has too many plugin rows.");
        }

        foreach (var plugin in plugins.EnumerateArray())
        {
            ValidatePlugin(plugin);
        }

        var artifacts = RequireArray(root, "artifacts");
        if (artifacts.GetArrayLength() > 10_000)
        {
            throw new InvalidOperationException("Normalized document has too many artifacts.");
        }

        var stableIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var artifact in artifacts.EnumerateArray())
        {
            ValidateArtifact(artifact);
            if (!stableIds.Add(artifact.GetProperty("stableId").GetString()!))
            {
                throw new InvalidOperationException("Normalized artifact stable ids must be unique.");
            }
        }
    }

    internal static NormalizedDocument ToDocument(JsonElement root)
    {
        var plugins = root.GetProperty("plugins").EnumerateArray()
            .Select(plugin => new NormalizedPluginRecord(
                plugin.GetProperty("name").GetString()!,
                plugin.GetProperty("version").GetString()!,
                plugin.GetProperty("status").GetString()!,
                ReadNullableInt(plugin, "exitCode"),
                plugin.GetProperty("rowCount").GetInt32(),
                ReadNullableString(plugin, "error")))
            .ToArray();

        var artifacts = root.GetProperty("artifacts").EnumerateArray()
            .Select(artifact => new NormalizedArtifactRecord(
                artifact.GetProperty("stableId").GetString()!,
                artifact.GetProperty("artifactType").GetString()!,
                artifact.GetProperty("name").GetString()!,
                ReadNullableDateTime(artifact, "occurredAtUtc"),
                artifact.GetProperty("isSuspicious").GetBoolean(),
                artifact.GetProperty("indicators").EnumerateArray()
                    .Select(indicator => indicator.GetString()!)
                    .ToArray(),
                artifact.GetProperty("data").Clone()))
            .ToArray();

        return new NormalizedDocument(
            root.GetProperty("schemaVersion").GetString()!,
            root.GetProperty("analysisRunId").GetInt32(),
            root.GetProperty("evidenceId").GetInt32(),
            root.GetProperty("correlationId").GetString()!,
            root.GetProperty("generatedAtUtc").GetDateTime(),
            plugins,
            artifacts);
    }

    private static void ValidatePlugin(JsonElement plugin)
    {
        RequireObject(plugin, "plugin row");
        EnsureProperties(plugin, PluginProperties, "plugin row");

        RequireString(plugin, "name", 100);
        RequireString(plugin, "version", 50);

        var status = RequireString(plugin, "status", 32);
        if (!PluginStatuses.Contains(status))
        {
            throw new InvalidOperationException("Plugin status is not allowed by the normalized schema.");
        }

        var exitCode = ReadNullableInt(plugin, "exitCode");
        if (exitCode.HasValue && exitCode.Value < 0)
        {
            throw new InvalidOperationException("Plugin exit code must be non-negative.");
        }

        var rowCount = plugin.GetProperty("rowCount").GetInt32();
        if (rowCount < 0)
        {
            throw new InvalidOperationException("Plugin row count must be non-negative.");
        }

        RequireNullableString(plugin, "error", 4000);
    }

    private static void ValidateArtifact(JsonElement artifact)
    {
        RequireObject(artifact, "artifact row");
        EnsureProperties(artifact, ArtifactProperties, "artifact row");

        var stableId = RequireString(artifact, "stableId", 100);
        if (stableId.Length == 0 || !stableId.All(character =>
                char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or ':' or '-'))
        {
            throw new InvalidOperationException("Artifact stable id contains unsupported characters.");
        }

        var artifactType = RequireString(artifact, "artifactType", 32);
        if (!ArtifactTypes.Contains(artifactType))
        {
            throw new InvalidOperationException("Artifact type is not allowed by the normalized schema.");
        }

        RequireString(artifact, "name", 300);
        ReadNullableDateTime(artifact, "occurredAtUtc");
        artifact.GetProperty("isSuspicious").GetBoolean();

        var indicators = RequireArray(artifact, "indicators");
        if (indicators.GetArrayLength() > 20)
        {
            throw new InvalidOperationException("Artifact has too many indicators.");
        }

        foreach (var indicator in indicators.EnumerateArray())
        {
            if (indicator.ValueKind != JsonValueKind.String ||
                !AllowedIndicators.Contains(indicator.GetString() ?? string.Empty))
            {
                throw new InvalidOperationException("Artifact indicator is not allowed by the normalized schema.");
            }
        }

        RequireObject(artifact.GetProperty("data"), "artifact data");
    }

    private static void EnsureProperties(JsonElement element, HashSet<string> allowed, string path)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name))
            {
                throw new InvalidOperationException($"Unexpected property in {path}.");
            }
        }
    }

    private static void RequireObject(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"{path} must be a JSON object.");
        }
    }

    private static JsonElement RequireArray(JsonElement parent, string name)
    {
        var value = parent.GetProperty(name);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException($"{name} must be an array.");
        }

        return value;
    }

    private static string RequireString(JsonElement parent, string name, int maxLength)
    {
        var value = parent.GetProperty(name);
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException($"{name} must be a string.");
        }

        var text = value.GetString() ?? string.Empty;
        if (text.Length == 0 || text.Length > maxLength)
        {
            throw new InvalidOperationException($"{name} has an invalid length.");
        }

        return text;
    }

    private static void RequireEqualString(JsonElement parent, string name, string expected, string path)
    {
        if (!string.Equals(RequireString(parent, name, 100), expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{path} does not match this run.");
        }
    }

    private static void RequireEqualInt(JsonElement parent, string name, int expected, string path)
    {
        var value = parent.GetProperty(name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var actual) || actual != expected)
        {
            throw new InvalidOperationException($"{path} does not match this run.");
        }
    }

    private static void RequireNullableString(JsonElement parent, string name, int maxLength)
    {
        var value = parent.GetProperty(name);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return;
        }

        if (value.ValueKind != JsonValueKind.String || (value.GetString()?.Length ?? 0) > maxLength)
        {
            throw new InvalidOperationException($"{name} has an invalid length.");
        }
    }

    private static string? ReadNullableString(JsonElement parent, string name)
    {
        var value = parent.GetProperty(name);
        return value.ValueKind == JsonValueKind.Null ? null : value.GetString();
    }

    private static int? ReadNullableInt(JsonElement parent, string name)
    {
        var value = parent.GetProperty(name);
        return value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();
    }

    private static DateTime? ReadNullableDateTime(JsonElement parent, string name)
    {
        var value = parent.GetProperty(name);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return RequireDateTime(value, name);
    }

    private static DateTime RequireDateTime(JsonElement value, string path)
    {
        if (value.ValueKind != JsonValueKind.String || !value.TryGetDateTime(out var result))
        {
            throw new InvalidOperationException($"{path} must be a valid date-time.");
        }

        return result;
    }
}
