using ForensIQ.Core.Abstractions;
using ForensIQ.Core.Integrations;

namespace ForensIQ.Infrastructure.Integrations;

/// <summary>
/// Deterministic advisory mock. It only correlates documented suspicious indicators from the request;
/// it does not call a model, browse URLs or interpret arbitrary strings from a memory dump.
/// </summary>
public sealed class MockAiCorrelationProvider : IAiCorrelationProvider
{
    public const string ContractVersion = "forensiq.ai.v1";

    public Task<AiCorrelationResponse> SubmitAsync(
        AiCorrelationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.Equals(request.SchemaVersion, ContractVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Unsupported AI contract version '{request.SchemaVersion}'.");
        }

        var suspicious = request.Artifacts
            .Where(artifact => artifact.IsSuspicious && artifact.Indicators.Count > 0)
            .Take(10)
            .ToArray();

        var findings = suspicious
            .Select((artifact, index) => ToFinding(artifact, index + 1))
            .ToArray();

        var summary = findings.Length == 0
            ? "AI interpretation: no documented suspicious indicators were present in the normalized artifacts."
            : $"AI interpretation: {findings.Length} advisory correlation finding(s) from documented indicators.";

        return Task.FromResult(new AiCorrelationResponse(
            SchemaVersion: ContractVersion,
            CorrelationId: request.CorrelationId,
            Model: request.Model,
            Summary: summary,
            Findings: findings));
    }

    private static AiFindingSuggestion ToFinding(AiArtifactInput artifact, int index)
    {
        var indicator = artifact.Indicators[0];
        var (title, category, severity, confidence, tactic, technique) = indicator switch
        {
            "encoded-command" => ("Encoded command line", "Execution", "High", 0.82m, "Execution", "T1059.001"),
            "hidden-process" => ("Hidden process", "Defense Evasion", "Critical", 0.91m, "Defense Evasion", "T1564"),
            "unsigned-module" => ("Unsigned module loaded", "Defense Evasion", "Medium", 0.68m, "Defense Evasion", "T1620"),
            "unusual-listening-port" => ("Unusual network port", "Command and Control", "High", 0.76m, "Command and Control", "T1071"),
            "registry-autostart" => ("Registry autostart change", "Persistence", "Medium", 0.71m, "Persistence", "T1547.001"),
            "known-suspicious-service" => ("Suspicious service", "Persistence", "High", 0.79m, "Persistence", "T1543.003"),
            "unexpected-driver" => ("Unexpected driver", "Privilege Escalation", "High", 0.8m, "Privilege Escalation", "T1068"),
            _ => ("Suspicious artifact", "Other", "Low", 0.55m, "Other", null),
        };

        return new AiFindingSuggestion(
            LocalId: $"ai-{index}",
            Title: title,
            Description: $"The normalized artifact '{artifact.Name}' matched the documented '{indicator}' rule. AI interpretation only; investigator review is required.",
            Category: category,
            Severity: severity,
            Confidence: confidence,
            AttackTechniqueId: technique,
            AttackTactic: tactic,
            EvidenceReferences: [$"artifact:{artifact.StableId}"]);
    }
}
