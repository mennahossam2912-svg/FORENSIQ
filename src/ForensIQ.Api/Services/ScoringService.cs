using System.Globalization;
using System.Text.Json;
using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using ForensIQ.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Api.Services;

internal sealed record ScoreRule(
    string RuleId,
    string Indicator,
    int Weight,
    int Cap,
    int Count,
    int Contribution);

internal sealed record ScoreComputation(
    int DeterministicScore,
    int? AiConfidence,
    int? AiScore,
    int BlendedScore,
    FindingSeverity Severity,
    IReadOnlyList<ScoreRule> Rules,
    string BreakdownJson);

/// <summary>
/// Deterministic `forensiq.score.v1` implementation. The rule score is always computed first; AI
/// confidence is advisory and only changes the stored blended score when it is present and validated.
/// </summary>
public sealed class ScoringService
{
    public const string Version = "forensiq.score.v1";

    private const int PluginFailureWeight = 8;
    private const int PluginFailureCap = 24;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static readonly (string Indicator, string[] Types, int Weight, int Cap)[] Rules =
    [
        ("encoded-command", ["Process"], 20, 60),
        ("hidden-process", ["Process"], 25, 50),
        ("unsigned-module", ["Module"], 15, 45),
        ("unusual-listening-port", ["NetworkConnection"], 18, 54),
        ("registry-autostart", ["Registry"], 12, 36),
        ("known-suspicious-service", ["Service"], 14, 42),
        ("unexpected-driver", ["Driver"], 16, 48),
        ("other-reviewed", ["Process", "NetworkConnection", "Module", "Registry", "Service", "Driver", "Handle", "User", "Other"], 5, 20),
    ];

    private readonly AppDbContext _db;
    private readonly IClock _clock;

    public ScoringService(AppDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    internal static ScoreComputation Compute(
        IReadOnlyList<NormalizedArtifactRecord> artifacts,
        IReadOnlyList<NormalizedPluginRecord> plugins,
        int? aiConfidence)
    {
        var matched = new List<ScoreRule>();
        var rawTotal = 0;

        foreach (var (indicator, allowedTypes, weight, cap) in Rules)
        {
            var count = artifacts.Count(artifact =>
                IsAllowedType(allowedTypes, artifact.ArtifactType) &&
                ContainsIndicator(artifact.Indicators, indicator));

            if (count == 0)
            {
                continue;
            }

            var contribution = Math.Min(count * weight, cap);
            rawTotal += contribution;
            matched.Add(new ScoreRule(indicator, indicator, weight, cap, count, contribution));
        }

        var failedPlugins = plugins.Count(plugin =>
            string.Equals(plugin.Status, "Failed", StringComparison.Ordinal) ||
            string.Equals(plugin.Status, "TimedOut", StringComparison.Ordinal));

        if (failedPlugins > 0)
        {
            var contribution = Math.Min(failedPlugins * PluginFailureWeight, PluginFailureCap);
            rawTotal += contribution;
            matched.Add(new ScoreRule(
                "plugin-failure", "plugin-status", PluginFailureWeight, PluginFailureCap, failedPlugins, contribution));
        }

        var deterministic = Math.Min(100, rawTotal);
        var aiScore = aiConfidence;
        var blended = aiScore is { } value
            ? (int)Math.Round(0.8m * deterministic + 0.2m * value, MidpointRounding.AwayFromZero)
            : deterministic;

        var breakdown = new
        {
            version = Version,
            matchedRuleIds = matched.Select(rule => rule.RuleId).ToArray(),
            rules = matched,
            pluginFailureWeight = PluginFailureWeight,
            pluginFailureCap = PluginFailureCap,
            deterministicWeight = 0.8m,
            aiWeight = 0.2m,
            deterministicScore = deterministic,
            aiScore,
            blendedScore = blended,
            severityBand = Band(deterministic).ToString(),
        };

        return new ScoreComputation(
            deterministic,
            aiConfidence,
            aiScore,
            blended,
            Band(deterministic),
            matched,
            JsonSerializer.Serialize(breakdown, JsonOptions));
    }

    internal async Task<ScoreVersion> ApplyRunScoreAsync(
        AnalysisRun run,
        ScoreComputation computation,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow.UtcDateTime;
        await _db.ScoreVersions
            .Where(score => score.AnalysisRunId == run.Id && score.ForensicFindingId == null && score.IsCurrent)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(score => score.IsCurrent, false),
                cancellationToken)
            .ConfigureAwait(false);

        var scoreVersion = new ScoreVersion
        {
            AnalysisRunId = run.Id,
            ForensicFindingId = null,
            Version = Version,
            DeterministicScore = computation.DeterministicScore,
            AiConfidence = computation.AiConfidence,
            BlendedScore = computation.BlendedScore,
            BreakdownJson = computation.BreakdownJson,
            IsCurrent = true,
            CreatedAtUtc = now,
        };

        _db.ScoreVersions.Add(scoreVersion);
        return scoreVersion;
    }

    internal ScoreVersion CreateFindingScore(
        AnalysisRun run,
        int findingId,
        ScoreComputation computation)
    {
        return new ScoreVersion
        {
            AnalysisRunId = run.Id,
            ForensicFindingId = findingId,
            Version = Version,
            DeterministicScore = computation.DeterministicScore,
            AiConfidence = computation.AiConfidence,
            BlendedScore = computation.BlendedScore,
            BreakdownJson = computation.BreakdownJson,
            IsCurrent = true,
            CreatedAtUtc = _clock.UtcNow.UtcDateTime,
        };
    }

    internal static FindingSeverity Band(int score) => score switch
    {
        < 25 => FindingSeverity.Low,
        < 50 => FindingSeverity.Medium,
        < 75 => FindingSeverity.High,
        _ => FindingSeverity.Critical,
    };

    internal static string FormatConfidence(decimal? confidence) =>
        confidence?.ToString("0.00", CultureInfo.InvariantCulture) ?? "unavailable";

    private static bool IsAllowedType(string[] allowedTypes, string artifactType)
    {
        foreach (var allowed in allowedTypes)
        {
            if (string.Equals(allowed, artifactType, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsIndicator(IReadOnlyList<string> indicators, string indicator)
    {
        foreach (var candidate in indicators)
        {
            if (string.Equals(candidate, indicator, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
