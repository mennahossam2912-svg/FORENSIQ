# ForensIQ build brief (working summary)

This file is the short, re-readable contract for every phase. The detailed prompt is the authority; this summary exists so long sessions do not drift.

## Product
AI-assisted digital forensics for Windows memory dumps. Investigator uploads a dump, Volatility 3 plugins run (mocked now), outputs are normalised into `forensiq.normalized.v1`, one AI correlation call produces findings/evidence references, a deterministic scoring engine explains risk, investigators confirm findings, and technical/executive PDF reports plus timeline/IOC/MITRE views are produced.

## Fixed stack
.NET 8 (`net8.0`), ASP.NET Core Web API, EF Core + SQL Server, JWT, Swagger, FluentValidation, Serilog, Polly. React + TypeScript + Vite, React Router, TanStack Query, Zod, Tailwind + shadcn-style components, Recharts. xUnit + FluentAssertions + Testcontainers/SQLite for backend; Vitest + Testing Library; Playwright happy path. Docker Compose: api, web, sqlserver. Non-root containers.

## Non-negotiable workflow
1. Sign up / log in.
2. Supervisor creates a case, assigns investigators.
3. Chunked, resumable memory-dump upload; server SHA-256 and custody entry.
4. Start analysis (background job, 202 + progress). MOCK Volatility.
5. Normalise all plugin outputs into one versioned JSON file.
6. Delete the raw dump in `finally` when Volatility reaches terminal success/failure/cancel. Persist deletion outcome and limitations.
7. Retain plugin/normalised outputs. Downstream retries use those; a new Volatility run needs a fresh upload.
8. Exactly one logical AI correlation submission per AnalysisRun, cached/outbox-protected.
9. Deterministic scoring rules + AI confidence, stored score breakdown and version.
10. Investigator confirms malicious or false positive with note/audit.
11. Timeline from findings/normalised events, chronological, suspicious highlighted.
12. Technical + executive PDF reports, AI explain, grounded chat, history, IOC export, MITRE heatmap, process tree, correlation graph.

## Must not exist
Plans, credits, quotas tied to money, pricing pages, payments, billing tables/endpoints/screens.

## Security and data rules
- Workspace tenancy + object-level authorization on every operation; deny by default; IDOR negative tests.
- Short JWT + rotating hashed refresh token in HttpOnly/Secure/SameSite=Strict cookie; access token in memory only.
- Generic auth errors, lockout/backoff, Argon2id or ASP.NET Identity PBKDF2 with >=600k iterations.
- DTOs, FluentValidation, max lengths, parameterised EF only.
- File uploads are hostile: size/extension/magic checks, random names, outside web root, inert bytes, quotas, path-traversal protection.
- AI data is untrusted: schema validation, evidence-reference validation, provenance, prompt-injection defence, server-side keys, SSRF-safe clients.
- Audit/custody append-only. No secrets or evidence content in logs. ProblemDetails without stack traces. Correlation ID everywhere.
- Raw dump deletion is honest: encryption/key destruction where supported; never promise physical overwrite on SSDs/cloud/COW storage.

## Phases (stop after each and report)
1. Scaffold, Docker, config, logging, health, global errors.
2. Database entities/configurations/indexes/migration/seed.
3. Auth, workspaces, roles, object-level authorization, negative tests.
4. Cases, assignments, audit, History.
5. Resumable upload, hashing, custody, dump deletion + sweeper.
6. Integrations/interfaces/mocks/contracts, pipeline, normaliser, AI once-per-run, scoring.
7. Findings review, IOCs, timeline, MITRE, reports/PDF, explain/chat.
8. React frontend against real backend.
9. Hardening, rate limits, CSP, dependency audits, 50k seed + measured performance.
10. Full test run, Playwright, docs, acceptance checklist.

## Definition of done (each phase)
Build/tests/format/lint pass; every new endpoint has anonymous/wrong-role/wrong-owner/correct tests; traceability and authorization matrices updated; docs/ERD match code; secrets scan and vulnerable-package scans reported; limitations stated honestly.
