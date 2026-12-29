# Architecture

Status: Phase 5 backend. Updated in every later phase.

```mermaid
flowchart LR
  B[Browser: React + TypeScript] -->|HTTPS /api/v1| A[ForensIQ.API]
  A -->|application services / ports| C[ForensIQ.Core]
  A -->|EF Core / integrations| I[ForensIQ.Infrastructure]
  I -->|EF Core| S[(SQL Server)]
  I -->|files| F[(Protected evidence volume)]
  I -->|HTTP, server-side key| V[Volatility runner]
  I -->|HTTP, server-side key| AI[AI service]
  A -->|SSE / polling| B
```

## Layers
| Project | Contains | Must not reference |
|---|---|---|
| `ForensIQ.Core` | entities, enums, domain rules, ports (`IClock`, `IVolatilityRunner`, `IAi*`, `IEvidenceStorage`, `IEmailSender`, `IMalwareScanner`, `IIocEnrichmentProvider`), result types | Infrastructure, API |
| `ForensIQ.Infrastructure` | `AppDbContext`, Fluent configurations, migrations, storage, Mock/HTTP integrations, jobs, PDF, email | API |
| `ForensIQ.API` | controllers, request DTOs/validators, auth/policies/handlers, middleware, composition root, SSE | — |
| `ForensIQ.Tests` | unit, integration, contract tests | — (test project) |
| `web/` | React UI | — |

## Request pipeline (Phase 1)

1. Correlation id (validated/generated, echoed, pushed into Serilog context).
2. Serilog request logging.
3. Security headers (CSP, no-sniff, frame deny, no-store for API/health).
4. Global exception handler → RFC 7807.
5. Status-code pages → RFC 7807 for 401/403/404/429 responses without a body.
6. Response compression, Production HSTS/HTTPS redirection.
7. CORS allow-list, unmatched-route 404, rate limiter.
8. Authentication → authorization (deny by default) → endpoints.
9. Health endpoints are explicit anonymous allow-list entries; everything else requires a user.

## Phase 5 evidence flow

`EvidenceController` is thin: `EvidenceService` resolves case access and owns upload state,
`EvidenceAccessService` applies object-level rules, `CustodyService`/`AuditService` append immutable
records, and `IEvidenceStorage` performs all file IO under the protected root. `StartAsync` creates
the metadata row, upload session and first custody entry in one transaction so generated keys are
valid. `UploadChunkAsync` serialises chunk writes in-process, appends or truncates through the storage
port, and `CompleteAsync` streams the final bytes through `IncrementalHash`. `RawDumpDeletionService`
is the single honest deletion path shared by manual deletion, the sweep, and the future Phase 6
`finally` block. `RawDumpSweepWorker` is an in-process `BackgroundService`; its work is represented
by durable `JobRecords` leases, but there is no distributed coordinator in this prototype.

## Cross-cutting rules
- Controllers map request → one application service → response. No EF entities leave the API.
- All list endpoints are paginated (max 100). Reads use `AsNoTracking()` and projections.
- Background work never runs inside an HTTP request; API returns `202` + run/job id and progress is observable (SSE with polling fallback).
- Correlation ID is accepted/validated and echoed on every response and structured log line.
- All errors become RFC 7807 `ProblemDetails`; no stack traces or internal messages reach clients.
- Security headers and strict CORS are applied at the edge. HTTPS/HSTS is enforced outside Development.
- Every sensitive operation writes an append-only audit/custody record.
