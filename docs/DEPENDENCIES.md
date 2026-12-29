# Dependencies and purpose

Every package must have a documented purpose. Versions are pinned and upgraded deliberately.
Warnings are errors; the vulnerable-package scan is part of CI.

## API — `src/ForensIQ.Api`

| Package | Version | Purpose |
|---|---|---|
| Microsoft.AspNetCore.Authentication.JwtBearer | 8.0.34 | JWT bearer validation for the deny-by-default policy. |
| Swashbuckle.AspNetCore | 8.1.4 | Development-only OpenAPI document and Swagger UI. |
| Serilog.AspNetCore | 8.0.3 | Structured logging, request logging, DI integration. |
| Serilog.Sinks.Console | 6.1.2 | Console sink (container-friendly). |
| Serilog.Sinks.File | 8.0.0 | Optional local file sink (`Serilog__WriteToFile=true`). |
| FluentValidation | 11.4.0 | Request-model validation from Phase 3 onward; package added now so validation starts with the first request model. |
| Polly | 8.9.1 | Resilience policies for real Volatility/AI HTTP clients in Phase 6. |

## Infrastructure — `src/ForensIQ.Infrastructure`

| Package | Version | Purpose |
|---|---|---|
| Microsoft.EntityFrameworkCore.SqlServer | 8.0.34 | SQL Server provider, retries, pooling. |
| Microsoft.EntityFrameworkCore.Design | 8.0.34 | `dotnet ef` design-time support (`AppDbContextFactory`). |
| Microsoft.Extensions.Diagnostics.HealthChecks | 8.0.34 | Health-check abstractions for the readiness database check. |
| Microsoft.Extensions.Hosting.Abstractions | 8.0.1 | `IHostEnvironment` used to resolve the storage root. |
| Microsoft.Extensions.Options.ConfigurationExtensions | 8.0.0 | Bind option classes to configuration sections. |
| Microsoft.Extensions.Options.DataAnnotations | 8.0.0 | Data-annotation option validation at startup. |
| QuestPDF | 2026.9.2 | Server-side PDF generation in Phase 7 (Community licence, academic use — see `ASSUMPTIONS.md`). |

## Tests — `tests/ForensIQ.Tests`

| Package | Version | Purpose |
|---|---|---|
| Microsoft.NET.Test.Sdk | 17.14.2 | Test host (upgraded to remove vulnerable transitive 4.3.0 packages). |
| xunit | 2.9.3 | Test framework. |
| xunit.runner.visualstudio | 3.1.5 | Test discovery/execution. |
| FluentAssertions | 7.2.2 | Readable assertions (7.x remains Apache-2.0). |
| Microsoft.AspNetCore.Mvc.Testing | 8.0.34 | `WebApplicationFactory` integration tests. |
| Testcontainers.MsSql | 4.10.0 | Optional Docker-guarded SQL Server migration test (`FORENSIQ_DOCKER_TESTS=1`); not run by default. |
| SSH.NET | 2026.0.1 | Test-only transitive pin for Testcontainers; 2026.0.0+ patches CVE-2026-48798 and CVE-2026-85756. |
| coverlet.collector | 8.0.1 | Coverage collection in CI. |

## Removed / rejected

| Package | Reason |
|---|---|
| Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore | Replaced by a small explicit `DatabaseHealthCheck` so the timeout and failure behaviour are owned by the application and no unused package remains. |
| FluentValidation.AspNetCore | Not needed; explicit validators plus an action filter keep the pipeline observable. |
| Hangfire / Quartz | Background work uses `Channel<T>` + durable DB job records (see `ASSUMPTIONS.md`). |
| Any billing/payment package | The product has no billing of any kind. |
