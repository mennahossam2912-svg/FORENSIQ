# Requirements traceability

Status values: **Done** (implemented and verified in this repository), **Not started**, **Mocked**
(behaviour works but the integration is a mock), **Not verified** (no environment to prove it).

## Phase 1 gate

| Requirement | Status | Evidence |
|---|---|---|
| Solution with Core / Infrastructure / API / Tests, `net8.0` | Done | `ForensIQ.sln`, project references, clean build |
| SQL Server + EF Core wiring, no implicit migrations | Done | `InfrastructureServiceCollectionExtensions`, `AppDbContext`, `AppDbContextFactory` |
| Validated configuration, no committed secrets | Done | options validators, startup failure tests, `.env.example` |
| Serilog + correlation ids | Done | `Program.cs`, `CorrelationIdMiddleware`, request logging |
| `/health/live` and `/health/ready` | Done | endpoint tests, ready check wiring test |
| RFC 7807 errors without leaks | Done | exception/status-page tests |
| Deny-by-default authorization | Done | 401 tests for explicit and implicit endpoints |
| Security headers, CORS allow-list, limits | Done | header tests, CORS config validation, rate-limit test |
| Evidence storage abstraction with traversal protection | Done | storage tests (POSIX + Windows cases) |
| Pagination primitives with hard max 100 | Done | pagination tests |
| Dockerfile / Compose / CI skeleton | Done (Compose images **Not verified**) | `Dockerfile`, `docker-compose.yml`, CI workflow; Docker unavailable locally |
| No billing/plans/credits/payments anywhere | Done | no such code exists |

## Phase 2 gate

| Requirement | Status | Evidence |
|---|---|---|
| 33-table SQL Server model + Fluent configurations | Done | `AppDbContext`, `Persistence/Configurations/*`; model tests |
| Single initial migration with append-only triggers | Done | `20261212005504_InitialCreate`; LocalDB migration test |
| Amendment: priority/reference/tags/description/current stage/stage events/notification targets | Done | migration, CHECK constraints, filtered index; schema tests and integration tests |
| ERD documented and kept in sync | Done | `docs/erd.md`; `ErdDocumentationTests` |
| Real SQL Server schema verification | Done (LocalDB) | 34 tables, 61 FKs, 62 CHECKs, 2 triggers, cascade/restrict tests |
| Docker/Testcontainers verification | Not verified | Docker absent; opt-in test only |
| Fake seed data covering every UI state | Done (fake, dev-only) | `ForensIQ.Seeder`; idempotency/coverage integration test |
| UI design stored, no frontend code | Done | `docs/UI_DESIGN_SPEC.md`, `design/stitch/README.md` |
| Idempotent deployment script | Done | `database/forensiq-schema.sql` |
| Evidence lifecycle -> UI label mapping | Done | `docs/EVIDENCE_LIFECYCLE.md` |
| Release build/tests/format/vulnerability scan | Done | `docs/PHASE_2_REPORT.md` |

## Phase 3 gate

| Requirement | Status | Evidence |
|---|---|---|
| Registration, login, refresh, logout, email verification, forgot/reset password | Done | `AuthController`, `AuthService`, `AuthEndpointsTests` |
| Short JWT access token + rotating hashed refresh token in HttpOnly/SameSite=Strict cookie | Done | `AccessTokenIssuer`, `AuthCookieWriter`, `RefreshTokens`; rotation/reuse tests |
| CSRF double-submit header on refresh/logout | Done | `AuthCookieWriter.IsCsrfRequestValid`; missing/mismatched header tests |
| PBKDF2 >= 600k iterations, password policy, lockout | Done | `AuthenticationRules`, `PasswordHasherOptions.IterationCount = 600_000`; lockout test |
| Generic auth errors and no account enumeration | Done | identical login detail, dummy-hash verification, generic register/forgot responses; tests |
| FluentValidation on every request model + ProblemDetails | Done | `Validation/Validators.cs`, `ValidationFilter`; validation tests |
| DTO-only API boundary, no EF entity binding | Done | `Contracts/*`, controllers accept DTOs, services return DTOs |
| Workspace CRUD, members, roles, invitations | Done | `WorkspaceService`, `WorkspacesController`, `WorkspaceAuthorizationTests` |
| Object-level authorization: non-member 404, wrong role 403 | Done | `WorkspaceAccessService`; negative tests for every workspace route |
| Owner/self protections | Done | owner demotion/removal 400, self-removal 400, self-demotion 400; tests |
| Invitation email binding, single use, hashed, 7-day expiry | Done | `WorkspaceInvitation` + token hash; mismatch/replay tests |
| Anonymous allow-list preserved, deny-by-default fallback unchanged | Done | `[AllowAnonymous]` only on `AuthController` and health; anonymous tests |
| Auth rate-limit policy | Done | `ApiServiceCollectionExtensions` `auth` policy; 429 path shared with global limiter |
| Audit writes for auth and membership events | Done | `AuditService` calls inside the same `SaveChanges` |
| Release build/tests/format/vulnerability scan | Done | `docs/PHASE_3_REPORT.md` |
| Docker/Testcontainers auth verification | Not verified | Docker absent; LocalDB used instead |

## Phase 4 gate

| Requirement | Status | Evidence |
|---|---|---|
| Supervisor-only case creation with initial investigator assignment | Done | `CaseService.CreateAsync`, `CasesController`; `CaseEndpointsTests` |
| Case detail/edit with optimistic concurrency | Done | `RowVersion` base64 token; stale write returns 409; tests |
| Case lifecycle with allowed transitions and close timestamp | Done | `AllowedTransitions` table; invalid transition 409; tests |
| Investigator assignment and revocation | Done | `POST/DELETE /cases/{id}/assignments`; active-only duplicates 409, invalid target 400; tests |
| Soft delete with supervisor-only protection | Done | `DELETE /cases/{id}`; investigator 403, non-member 404; tests |
| Role-scoped case list with filters, search, sorting and pagination | Done | `GET /api/v1/cases`; supervisor sees all, investigator only assigned; max page size 100 |
| Case history API from the append-only audit log | Done | `GET /api/v1/cases/{id}/history`; records create/update/assign/status/delete |
| Workspace change-log API | Done | `GET /api/v1/workspaces/{id}/history`; member-only, non-member 404 |
| Dashboard summary with honest unavailable metrics | Done | `GET /api/v1/dashboard/summary`; role-scoped counts; no fabricated evidence/finding totals |
| Object-level authorization: non-member and unassigned investigator 404, wrong role 403 | Done | `CaseAccessService`; probes across every case route; tests |
| Audit writes for case lifecycle and assignments | Done | same `SaveChanges` as the change, append-only table |
| Release build/tests/format/vulnerability scan | Done | `docs/PHASE_4_REPORT.md` |
| Docker/Testcontainers case verification | Not verified | Docker absent; LocalDB used instead |

## Phase 5 gate

| Requirement | Status | Evidence |
|---|---|---|
| Chunked, resumable upload with exact sequential chunk sizes | Done | `EvidenceService.StartAsync/UploadChunkAsync/CompleteAsync`, `EvidenceEndpointsTests`; 409 for duplicate/out-of-order/replayed chunks |
| Streamed hostile-byte handling, random server names, traversal-safe storage | Done | `UploadRules`, `LocalEvidenceStorage`, `IEvidenceStorage.OpenAppendAsync/TruncateAsync`; storage/unit tests |
| Server-computed SHA-256 and optional client hash check | Done | streaming `ComputeSha256Async`; mismatch rejects the upload; tests assert stored hash |
| Append-only custody for create, upload start/complete, hash, download and deletion | Done | `CustodyService`, `EvidenceCustodyLog`; endpoint test asserts all actions |
| Evidence list/detail/download/verify/custody endpoints | Done | `EvidenceController`; object-level access via `CaseAccessService`/`EvidenceAccessService`; 401/403/404/200 probes |
| Explicit raw-dump deletion separate from metadata soft delete | Done | `DELETE /evidence/{id}` vs `POST /evidence/{id}/raw-dump/deletion`; repeated deletion is idempotent; test verifies file removal/conflict on download |
| Honest deletion outcome, method, verification and no secure-overwrite claim | Done | `RawDumpDeletionService`; evidence/run/custody/audit rows; `docs/ASSUMPTIONS.md` item 88 |
| Expired upload and terminal-run raw-dump sweep | Done (in-process/single-instance) | `RawDumpSweeper`, `RawDumpSweepWorker`, durable `JobRecords`; forced sweep test asserts both paths |
| Upload limits, TTL and executable-extension deny list configuration | Done | `StorageOptions`, `StorageOptionsValidator`, appsettings/`.env.example`/Compose; options tests |
| No billing/plan/credit/payment functionality | Done | no such tables, endpoints, UI or config; quotas are safety limits only |
| Release build/tests/format/vulnerability scan | Done | `docs/PHASE_5_REPORT.md` |
| Docker/Testcontainers upload verification | Not verified | Docker absent; SQL-backed tests run against disposable LocalDB only |

## Product workflow (later phases)

| # | Workflow step | Status | Phase |
|---|---|---|---|
| 1 | Sign up / log in | Done | 3 |
| 2 | Supervisor creates case, assigns investigators | Done | 4 |
| 3 | Chunked resumable upload, SHA-256, custody entry | Done | 5 |
| 4 | Start analysis (202 + progress) with mock Volatility | Not started | 6 |
| 5 | Normalise plugin outputs to versioned JSON | Not started | 6 |
| 6 | Delete raw dump in `finally` at terminal state | Service Done; `finally` wiring Not started | 5/6 |
| 7 | One logical AI correlation call per run, retries safe | Not started | 6 |
| 8 | Deterministic scoring + AI confidence, stored breakdown | Not started | 6 |
| 9 | Confirm malicious/false positive with audit note | Not started | 7 |
| 10 | Timeline with suspicious highlight | Not started | 7 |
| 11 | Technical/executive PDF reports, explain, grounded chat | Not started | 7 |
| 12 | IOC export, MITRE heatmap, process tree, correlation graph, comparison | Not started | 7–8 |

## Cross-cutting requirements

| Requirement | Status | Phase |
|---|---|---|
| Object-level authorization + IDOR negative tests | Done (workspace and case scope) | 3+ |
| Refresh-token rotation, CSRF header, reuse detection | Done | 3 |
| FluentValidation on every request model | Done (all current request DTOs) | 3+ |
| Streamed upload, allow-list, random names, inert storage | Done | 5 |
| Append-only audit/custody logs | Schema Done (Phase 2); auth/workspace audit writes Done (Phase 3); case/history writes Done (Phase 4); evidence custody writes Done (Phase 5) | 2–5 |
| AI schema/reference validation, provenance, injection defence | Not started | 6–7 |
| Reports from validated server-side data, versioned | Not started | 7 |
| React UI against real backend | Not started | 8 |
| 50k-artifact performance measurement | Not started | 9 |
| Playwright happy path, full acceptance sweep | Not started | 10 |
