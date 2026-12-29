# ForensIQ

AI-assisted memory forensics for Windows memory dumps. Investigators upload a memory image,
Volatility plugins run in the background, outputs are normalised, an AI correlation service proposes
findings with evidence references, a deterministic scoring engine explains risk, and technical plus
executive PDF reports are produced.

This repository is built in phases. **Current status: Phase 2 complete pending approval (full SQL
Server schema, initial migration with append-only triggers, fake demo seeder, ERD and stored UI design
specification).** No HTTP feature endpoints or frontend code exist yet; see `docs/PHASE_2_REPORT.md`
and `docs/TRACEABILITY.md`.

## Stack

| Area | Choice |
|---|---|
| API | .NET 8 (`net8.0`), ASP.NET Core Web API, controllers |
| Data | EF Core 8, SQL Server 2022 |
| Auth | JWT access tokens + rotating refresh cookies (Phase 3) |
| Validation | FluentValidation (Phase 3+) |
| Logging | Serilog structured logging with correlation ids |
| Integrations | Mock + real HTTP implementations, selected by configuration only (Phase 6) |
| Frontend | React + TypeScript + Vite (Phase 8) |
| Tests | xUnit, FluentAssertions, `WebApplicationFactory`; Playwright in Phase 10 |
| Runtime | Docker Compose: api + sqlserver now, web in Phase 8 |

## Repository layout

```
docs/                     build brief, assumptions, architecture, ERD, security, phase evidence
design/stitch/            Stitch screen export contract (no exports yet)
schemas/                  versioned contracts (populated from Phase 6)
database/                 idempotent SQL Server deployment script
src/ForensIQ.Core/        entities, ports, domain rules (no infrastructure dependencies)
src/ForensIQ.Infrastructure/ EF Core, storage, integrations, background jobs
src/ForensIQ.Api/         controllers, DTOs, auth policies, middleware, composition root
src/ForensIQ.Seeder/      fake, development-only demo data CLI (never shipped with the API)
tests/ForensIQ.Tests/     unit + SQL Server integration tests
web/                      React frontend (Phase 8)
```

## Prerequisites

- .NET SDK 8.0.100 or newer that can target `net8.0` (the repository pins `8.0.100` in `global.json`
  with `rollForward: latestMajor`).
- SQL Server 2022 (local instance, LocalDB, or Docker) for anything that uses the database.
- Docker Desktop/Engine for Compose and the optional Testcontainers test (not installed on the
  authoring machine; see limitations).
- Node.js 20+ from Phase 8 onward.

## Configuration (no secrets in source)

No credentials or signing keys are committed. The API validates configuration on startup and fails
with a clear message when something is missing.

Required values for local development (user secrets are loaded automatically in Development):

```powershell
dotnet user-secrets --project src/ForensIQ.Api set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=ForensIQ;User Id=sa;Password=<your-local-password>;Encrypt=True;TrustServerCertificate=True"
dotnet user-secrets --project src/ForensIQ.Api set "Jwt:SigningKey" "$(openssl rand -base64 48)"
```

`appsettings.Development.json` already provides local CORS (`http://localhost:5173`), storage
(`App_Data/evidence`), issuer/audience and logging levels. Alternatively use environment variables:

| Setting | Environment variable |
|---|---|
| SQL Server connection | `ConnectionStrings__DefaultConnection` |
| JWT issuer / audience / key | `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey` |
| Allowed browser origins (comma separated) | `Cors__AllowedOrigins` |
| Evidence storage root | `Storage__RootPath` |
| Allowed Host headers | `AllowedHosts` |
| Integration mode | `Integrations__Volatility__Mode`, `Integrations__Ai__Mode` |
| Rate limit | `RateLimiting__PermitLimit`, `RateLimiting__WindowSeconds` |
| Optional file logging | `Serilog__WriteToFile=true` |

The JWT signing key must be at least 32 bytes. Never reuse a production key in development and never
commit the `.env` file.

## Run locally

```powershell
dotnet restore ForensIQ.sln
dotnet run --project src/ForensIQ.Api
```

- Swagger UI (Development only): <http://localhost:5000/swagger>
- Liveness (anonymous, no database): <http://localhost:5000/health/live>
- Readiness (anonymous, checks SQL Server): <http://localhost:5000/health/ready>
- Authenticated diagnostic probe: `GET /api/v1/system/info` (expect 401 without a token)

The API never calls `Migrate()` or seeds data implicitly. The schema is created by an explicit
migration or the seeder.

## Database (Phase 2)

One initial migration creates 33 application tables plus `__EFMigrationsHistory`, 61 foreign keys, 62
CHECK constraints and 2 append-only triggers. See `docs/DATABASE.md` and `docs/erd.md`.

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=ForensIQ_Dev;Trusted_Connection=True;TrustServerCertificate=True'
dotnet build src/ForensIQ.Infrastructure/ForensIQ.Infrastructure.csproj -c Debug
dotnet ef database update --project src/ForensIQ.Infrastructure --startup-project src/ForensIQ.Infrastructure --no-build
```

`database/forensiq-schema.sql` is the generated idempotent deployment script. Regenerate it after a
model change, then apply it with `sqlcmd -I` (quoted identifiers on; the filtered indexes require it):

```powershell
dotnet ef migrations script --idempotent --project src/ForensIQ.Infrastructure --startup-project src/ForensIQ.Infrastructure --no-build -o database/forensiq-schema.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -I -d ForensIQ_Dev -i database/forensiq-schema.sql -b
```

Fake demo data (development only, never reachable from the API/UI):

```powershell
$env:Storage__RootPath = "$PWD\storage"
dotnet run --project src/ForensIQ.Seeder -- --migrate --connection "Server=(localdb)\MSSQLLocalDB;Database=ForensIQ_Dev;Trusted_Connection=True;TrustServerCertificate=True"
```

Demo accounts: `supervisor@forensiq.local`, `investigator@forensiq.local`,
`analyst@forensiq.local`; password `ForensIQ!Demo2026`. The seeder is idempotent and refuses
Production unless `--allow-production` is passed.

## Build, format, test

```powershell
dotnet build ForensIQ.sln
dotnet format ForensIQ.sln --verify-no-changes
dotnet test ForensIQ.sln
```

Warnings are errors (`Directory.Build.props`). CI runs the same commands in
`.github/workflows/ci.yml`, plus a vulnerable-package check and a basic hardcoded-secret scan.

## Docker Compose

```powershell
Copy-Item .env.example .env
# edit .env: set SQLSERVER_SA_PASSWORD, the matching password inside
# ConnectionStrings__DefaultConnection, and Jwt__SigningKey
docker compose up --build
```

The API is exposed at <http://localhost:5000>; SQL Server at `localhost:1433`. Evidence files live in
the `evidence-data` volume. Compose runs Development mode for local use; production must terminate
TLS in front of the API.

**Not verified on this machine:** Docker is not installed on the authoring machine, so `docker
compose up` and image builds are reported as unverified until Docker is available.

## Security summary

- Deny by default: the fallback authorization policy requires an authenticated user. Only the health
  endpoints are anonymous through Phase 2; auth endpoints join the explicit allow-list in Phase 3.
- Unknown routes return 404 before authorization so tenant/existence information is not leaked.
- ProblemDetails on every error path; no stack traces or internal messages to clients.
- Strict CORS allow-list, security headers, no-store caching for API responses, correlation ids.
- Rate limiting per client address with `Retry-After`.
- Evidence storage resolves every path inside a configured root and rejects traversal.
- JWT validation parameters are strict; configuration is validated at startup.
- No billing, plans, credits, pricing, payments or subscriptions exist anywhere.

See `docs/SECURITY.md` for implemented controls and the Phase 3+ roadmap.

## Documentation

- `docs/BUILD_BRIEF.md` — binding phase contract
- `docs/ASSUMPTIONS.md` — every recorded assumption
- `docs/ARCHITECTURE.md`, `docs/DATABASE.md`, `docs/erd.md`, `docs/SECURITY.md`, `docs/PERFORMANCE.md`
- `docs/ACCEPTANCE_CRITERIA.md`, `docs/TRACEABILITY.md`, `docs/AUTHORIZATION_MATRIX.md`
- `docs/EVIDENCE_LIFECYCLE.md`, `docs/UI_DESIGN_SPEC.md`, `design/stitch/README.md`
- `docs/IMPLEMENTATION_AUDIT.md`, `docs/PHASE_1_REPORT.md`, `docs/PHASE_2_REPORT.md`
- `docs/DEPENDENCIES.md` — package purpose and rejected alternatives
