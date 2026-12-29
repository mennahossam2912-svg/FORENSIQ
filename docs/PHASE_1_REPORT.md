# Phase 1 report — scaffold, configuration, logging, health, errors

Date: 2026-12-11. Status: implementation complete; gate commands listed below. Stopped for approval
before Phase 2.

## What was built

### Solution and projects

- `ForensIQ.sln` with `ForensIQ.Core`, `ForensIQ.Infrastructure`, `ForensIQ.Api`, `ForensIQ.Tests`,
  all targeting `net8.0`.
- Dependency direction enforced: Core has no infrastructure references; Infrastructure references
  Core; API references both; tests reference all.
- `global.json` pins SDK 8.0.100 with `rollForward: latestMajor`; `Directory.Build.props` enables
  nullable, analyzers and warnings-as-errors.
- `.editorconfig`, `.gitignore`, `.dockerignore`, `.env.example`, `README.md`.

### API pipeline

- Validated options with fail-fast startup: JWT (>=32-byte key, issuer, audience), CORS
  (explicit origins, no wildcard, https outside loopback), storage root, rate limits, integration
  mode (Mock/Real with https + API key when Real).
- Serilog console logging (optional file sink via `Serilog__WriteToFile=true`) with correlation
  ids, client IP and request logging.
- `CorrelationIdMiddleware`: safe-charset validation, generation, response echo, Serilog context.
- `SecurityHeadersMiddleware`: CSP, nosniff, frame deny, referrer policy, permissions policy,
  cross-origin policies, no-store for API/health; relaxed for development Swagger UI.
- `GlobalExceptionHandler` + status-code pages: RFC 7807 for 500/401/404/429 without stack traces.
- Unknown routes return 404 before authorization; fallback policy protects every matched endpoint
  that lacks explicit authorization metadata.
- Rate limiting: fixed window per client address (300/min default), `Retry-After`, health exempt.
- CORS allow-list with correlation-id exposed; response compression for JSON/problem+json.
- `/health/live` (no checks) and `/health/ready` (ready-tagged checks, currently SQL Server) with
  a JSON writer that never exposes exception details.
- Authenticated `GET /api/v1/system/info` diagnostic probe.
- Swagger with bearer security definition, Development only.

### Infrastructure

- EF Core 8 + SQL Server with retry on failure, command timeout, pooling.
- `AppDbContext` (empty model; schema Phase 2), design-time factory requiring an environment
  connection string.
- `LocalEvidenceStorage` rooted outside the web root with traversal/rooted-path rejection.
- `SystemClock`, `IClock`, options validators, health-check registration.

### Tests (38 total, all passing)

- Health: live 200, ready healthy 200, ready unhealthy 503, no-store header, no exception leakage.
- Authorization: anonymous 401, fallback-policy 401 for an endpoint without `[Authorize]`, valid
  JWT 200, token signed with another key 401.
- Errors: unknown route 404 ProblemDetails, correlation id echo, unsafe correlation id replaced,
  unhandled exception 500 without internal details.
- Security headers on API responses.
- Rate limit 429 + `Retry-After`.
- Storage roundtrip, traversal (POSIX + Windows), absolute paths, blank paths.
- Pagination defaults/clamps/hard max 100.
- JWT and integration options validation (short key, missing issuer, Real requires https + key,
  loopback http allowed).
- Infrastructure registration: database readiness check, storage, clock, missing connection
  string, invalid storage/integration options.

### Docker / CI

- Multi-stage non-root API Dockerfile (`mcr.microsoft.com/dotnet/aspnet:8.0`, `APP_UID`).
- Compose: SQL Server 2022 with healthcheck + API on port 5000 and an evidence volume. The web
  container is deferred to Phase 8 (recorded in `ASSUMPTIONS.md`).
- CI: restore, `dotnet format --verify-no-changes`, Release build, tests with TRX + coverage,
  vulnerable-package check, basic hardcoded-secret scan. Frontend job added in Phase 8.

## Verification evidence

Commands run locally on 2026-12-11 with SDK 10.0.301 targeting `net8.0`:

| Command | Result |
|---|---|
| `dotnet build ForensIQ.sln -c Release` | Succeeded, 0 warnings, 0 errors |
| `dotnet test ForensIQ.sln -c Release` | 38 passed, 0 failed, 0 skipped |
| `dotnet format ForensIQ.sln --verify-no-changes` | Passed with no changes |
| Real Kestrel smoke run (`http://127.0.0.1:5099`) | `/health/live` 200 Healthy; `/health/ready` 503 Unhealthy after the 10 s check timeout (no SQL Server locally, reported honestly); `/api/v1/system/info` 401 `application/problem+json`; unknown route 404 `application/problem+json`; correlation/security/cache headers present |
| `dotnet list package --vulnerable --include-transitive` | No vulnerable packages in any project (test SDK/xunit upgraded to remove vulnerable 4.3.0 transitives) |
| `docker compose config` / image build | **Not verified** — Docker is not installed on this machine |
| SQL Server readiness against a real server | **Not verified** — no SQL Server instance on this machine; the check is stubbed in tests and returned 503 in the smoke run |

## Mocked integrations / limitations

- Volatility and AI clients do not exist yet; configuration and validation for `Mock|Real` modes
  are wired, implementations arrive in Phase 6.
- Database schema, migrations, seeding, authentication endpoints, cases, uploads, findings, reports
  and the React UI are intentionally not implemented in Phase 1.
- Docker image and Compose runtime behaviour are unverified locally.
- Phase 1 health readiness uses a stub in integration tests; only the registration is verified.
- FluentValidation and Polly are referenced now but have no production caller yet; their purpose and
  activation phase are recorded in `docs/DEPENDENCIES.md`.

## Attention / decisions for the reviewer

- Startup intentionally requires the connection string and JWT signing key; `dotnet run` will fail
  with an actionable message until `dotnet user-secrets` (or environment variables) are set.
- The JWT signing key must be >=32 bytes; tests generate a runtime key and never commit one.
- Rate limiting currently covers every non-health endpoint with one global window; per-route auth
  limits come with Phase 3.
- The web container joins Compose in Phase 8 to avoid shipping a broken service.

## Next phase (awaiting approval)

Phase 2: full EF Core model, Fluent configurations, indexes, initial migration, seed CLI, ERD
documentation and SQL Server/Testcontainers integration tests.
