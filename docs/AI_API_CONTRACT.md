# ForensIQ AI API contract (`forensiq.ai.v1`)

Status: **Phase 6 contract for the mock implementation**. No external AI provider is wired. A real
provider must be selected only through `Integrations:Ai:Mode` and must satisfy this same contract.

## Boundary rules

- The AI client receives **normalized artifacts and metadata only**. Raw memory dumps, plugin byte
  output and user-provided prose are never sent to the model in Phase 6.
- The response is **advisory**. It never auto-confirms a finding; all generated findings start with
  `VerificationStatus.Pending`.
- All free text is untrusted. It is length-limited, stored as data, escaped on output and never
  rendered as HTML/Markdown source.
- All evidence references are validated against normalized artifact stable IDs for the same
  `AnalysisRun`. References to any other evidence, run, run-external ID or URL are rejected.
- The request and response are hashed with SHA-256 and stored on the durable `AiOutboxRequest`.
  Correlation IDs are carried from `AnalysisRun.CorrelationId` into the outbox and audit logs.

## Request envelope

```json
{
  "schemaVersion": "forensiq.ai.v1",
  "correlationId": "0f1e...",
  "analysisRunId": 17,
  "evidenceId": 9,
  "caseId": 3,
  "normalizedSchemaVersion": "forensiq.normalized.v1",
  "model": "mock-correlator-v1",
  "artifacts": [
    {
      "stableId": "proc-1148",
      "artifactType": "Process",
      "name": "powershell.exe",
      "isSuspicious": true,
      "indicators": ["encoded-command"],
      "data": { "pid": 1148, "parentPid": 1, "commandLine": "..." }
    }
  ]
}
```

Limits: at most 10,000 artifacts; artifact names at most 300 characters; indicator values must come
from the documented allow-list in `docs/SCORING.md`; `data` must be a JSON object. The entire request
is canonical JSON with stable property order before hashing.

## Response envelope

```json
{
  "schemaVersion": "forensiq.ai.v1",
  "correlationId": "0f1e...",
  "model": "mock-correlator-v1",
  "summary": "Advisory correlation summary.",
  "findings": [
    {
      "localId": "ai-1",
      "title": "Encoded PowerShell command line",
      "description": "The process command line matched the encoded-command rule.",
      "category": "Execution",
      "severity": "High",
      "confidence": 0.82,
      "attackTechniqueId": "T1059.001",
      "attackTactic": "Execution",
      "evidenceReferences": ["artifact:proc-1148"]
    }
  ]
}
```

### Validation rules

- `schemaVersion` must equal `forensiq.ai.v1`; `correlationId` must equal the request correlation ID.
- `model` must be a non-empty string of at most 100 characters.
- `summary` is required, at most 2,000 characters, and is labelled as AI interpretation in the UI.
- `findings` is required and contains at most 50 items; `localId` values are unique and at most 100
  characters.
- `title` is 1–300 characters; `description` is 1–4,000 characters; `category` is 1–100 characters.
- `severity` is one of `Low`, `Medium`, `High`, `Critical`.
- `confidence` is a number from 0 to 1. It is advisory and is stored separately from the
  deterministic score.
- `attackTechniqueId`, `attackTactic` and `description` are optional metadata bounded to 20, 100 and
  4,000 characters respectively.
- `evidenceReferences` is a non-empty array of at most 20 strings in the exact form
  `artifact:<stableId>`. Every stable ID must exist in the same run's normalized document. Any
  invalid, duplicate or unknown reference rejects the whole response.
- Unknown properties are rejected so a provider cannot smuggle instructions or URLs into the
  response.

## Exactly-one-call policy

- There is exactly one `AiOutboxRequest` per `AnalysisRun` (unique index on `AnalysisRunId`), with an
  idempotency key of `analysis-run:{runId}:forensiq.ai.v1`.
- The outbox row is created before the provider call with `RequestHash`, contract version and
  provider/model metadata. The provider call is attempted at most once.
- A deterministic pre-call validation failure, timeout, or provider error is recorded with
  `AttemptCount = 1` and the safe error text. Ambiguous outcomes are **never** resubmitted.
- A completed response is stored with `ResponseJson`, `ResponseHash`, contract version and completion
  time. Downstream retries read the cached response instead of calling the provider again.

## Current limitation

The mock correlates documented suspicious indicators into deterministic advisory findings. It does
not call a hosted model, has no network access, and cannot interpret arbitrary text from memory
dumps. This is deliberate: claiming real LLM analysis would be false.
