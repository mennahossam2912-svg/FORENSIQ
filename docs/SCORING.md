# Deterministic scoring (`forensiq.score.v1`)

Status: **Phase 6 implementation contract**. The deterministic score is the primary explainable
score. AI confidence is advisory, stored separately, and blended only after the deterministic score
is computed. Missing AI output never silently produces a zero score.

## Inputs

- Normalized artifacts from `forensiq.normalized.v1`, including their documented suspicious
  indicators.
- Plugin run status from the same analysis attempt.
- Optional AI confidence from a validated `forensiq.ai.v1` response.

## Indicator weights and caps

Each artifact contributes at most once per indicator. Repeated instances of the same indicator are
counted up to the cap so one noisy plugin cannot dominate the result.

| Indicator | Artifact types | Weight per artifact | Cap |
|---|---|---:|---:|
| `encoded-command` | Process | 20 | 60 |
| `hidden-process` | Process | 25 | 50 |
| `unsigned-module` | Module | 15 | 45 |
| `unusual-listening-port` | NetworkConnection | 18 | 54 |
| `registry-autostart` | Registry | 12 | 36 |
| `known-suspicious-service` | Service | 14 | 42 |
| `unexpected-driver` | Driver | 16 | 48 |
| `other-reviewed` | Any | 5 | 20 |
| Failed or timed-out plugin | Plugin status | 8 | 24 |

`deterministicScore = min(100, sum(capped indicator contributions) + capped plugin penalty)`.

Severity bands for a deterministic score are `0–24 Low`, `25–49 Medium`, `50–74 High`, and
`75–100 Critical`. They are advisory until an investigator confirms a finding.

## AI blending

- If validated AI confidence is present, `aiScore = round(confidence × 100)`.
- If it is missing, `aiScore` is null and `blendedScore = deterministicScore`.
- Otherwise `blendedScore = round(0.8 × deterministicScore + 0.2 × aiScore)`, with deterministic
  weight 0.8 and AI weight 0.2.
- `aiScore` and `aiConfidence` are stored separately from the deterministic score. The UI must
  label them "AI interpretation", never as observed or verified facts.

## Finding scores

A generated finding's deterministic score is computed only from the normalized artifacts referenced
by that finding. A response with no valid references is rejected. `RiskScore` stores the
deterministic value; `AiScore` and `AiConfidence` store the advisory values. `ScoreBreakdownJson`
contains the score version, matched rule IDs, per-rule contributions, caps, AI weight, and final
scores. `ProvenanceJson` contains the run ID, evidence ID, stable artifact IDs, outbox ID, contract
version, correlation ID and mock provider/model.

## Version history

`ScoreVersion.Version` is `forensiq.score.v1`. A new scoring run marks earlier versions for the same
`AnalysisRun` as not current and inserts a current row with the run-level breakdown. Existing
findings are never modified by a later scoring version.
