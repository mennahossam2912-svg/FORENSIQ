# Phase 3 report: authentication, workspaces, roles, object-level authorization

Status: **implemented and locally verified**. Docker/Testcontainers verification remains
**not verified** because Docker is absent on this machine. LocalDB was used for every
database-backed test.

## Scope delivered

### Authentication

- `POST /api/v1/auth/register` — validates the request, creates the user, a Personal workspace and
  a Supervisor membership in one transaction, issues a hashed email-verification token, writes the
  verification email to the development drop folder, and returns the same generic 202 envelope for
  new and duplicate addresses.
- `POST /api/v1/auth/login` — PBKDF2 verification (600,000 iterations), dummy-hash verification for
  unknown accounts, five-failure/15-minute lockout (423 while locked), verification and active flags
  enforced, generic 401 detail for every other failure, access token + rotating refresh session.
- `POST /api/v1/auth/refresh` — requires the refresh cookie and the `X-CSRF-Token` double-submit
  header, rotates the hashed token, revokes the family on reuse, and issues a new access token.
- `POST /api/v1/auth/logout` — idempotent, clears both cookies, requires CSRF when a refresh cookie
  is presented, revokes only a token that belongs to the caller.
- `POST /api/v1/auth/verify-email` — single-use, hashed, 24-hour token.
- `POST /api/v1/auth/forgot-password` — generic 200; hashed, single-use, one-hour reset token.
- `POST /api/v1/auth/reset-password` — consumes the token once, rehashes the password, clears
  lockout, and revokes every active refresh token for the user.

### Users and workspaces

- `GET /api/v1/users/me`, `PUT /api/v1/users/me` — own profile only; display name update.
- `GET/POST /api/v1/workspaces` — list the caller's active memberships; create a Team workspace.
- `GET/PUT /api/v1/workspaces/{id}` — read for members, rename for owner/Supervisor.
- `GET /api/v1/workspaces/{id}/members` — member list, paged (max 100).
- `PUT/DELETE /api/v1/workspaces/{id}/members/{userId}[/role]` — role change and soft removal for
  owner/Supervisor, with owner and self protections.
- `GET/POST /api/v1/workspaces/{id}/invitations`,
  `DELETE /api/v1/workspaces/{id}/invitations/{invitationId}` — Supervisor-only invitation
  management; hashed, single-use, 7-day tokens bound to the invited email.
- `POST /api/v1/workspaces/invitations/accept` — email-bound acceptance, replay-safe.

## Security controls

| Control | Implementation |
|---|---|
| Deny-by-default | Existing fallback policy unchanged; `[AllowAnonymous]` only on `AuthController` and health. |
| Short JWT | `AccessTokenIssuer`; 15-minute default, `sub`/`email`/`name` claims, `MapInboundClaims = false`. |
| Refresh cookie | HttpOnly, `SameSite=Strict`, path `/api/v1/auth`, Secure outside Development/Testing. |
| CSRF | Readable `forensiq_csrf` cookie + required `X-CSRF-Token` header, constant-time compare. |
| Refresh storage | SHA-256 hashes only; rotation, family ids, reuse detection and family revocation. |
| Refresh lifetime | Absolute family expiry: one day without "remember me", seven days with it; rotation cannot extend. |
| Passwords | PBKDF2-HMAC-SHA256, 600,000 iterations, Identity V3 compatibility mode. |
| Lockout | Five failures, 15 minutes, persisted on the user row; 423 only while locked. |
| Tokens at rest | SHA-256 hashes for verification, reset and invitation tokens; plaintext returned once. |
| Enumeration | Generic register/forgot responses, generic login detail, dummy hash for unknown accounts. |
| Object-level authorization | `WorkspaceAccessService` resolves membership first; non-member → 404, wrong role → 403. |
| Owner/self safety | Owner cannot be demoted or removed; no user can remove or demote themselves. |
| Audit | Registration, login, failed access, refresh, logout, verification, password reset, workspace creation, member changes, invitation events — same `SaveChanges`, append-only table. |
| Validation | FluentValidation for every request DTO via `ValidationFilter`; RFC 7807 responses. |
| Rate limiting | `auth` fixed-window policy per client IP (10/60 s default; 1000 in Testing). |
| Secrets | JWT signing key and connection string remain required configuration; no real secret in source. |

## Database

No schema change was required in Phase 3. The Phase 2 tables `Users`, `UserTokens`,
`RefreshTokens`, `Workspaces`, `WorkspaceMembers`, `WorkspaceInvitations`, `Notifications` and
`AuditLogs` are used as designed. The single `20261212005504_InitialCreate` migration is unchanged.

## Verification evidence

Environment: Windows, SQL Server LocalDB (`(localdb)\MSSQLLocalDB`), Release configuration,
`FORENSIQ_TEST_SQLSERVER_CONNECTION` set for the run.

| Gate | Result |
|---|---|
| `dotnet build -c Release` | Succeeded, 0 warnings, 0 errors |
| `dotnet test -c Release --no-build` | **64 passed, 0 failed, 0 skipped** (32 s) |
| `dotnet format --verify-no-changes --no-restore` | Exit 0 |
| `dotnet list ForensIQ.sln package --vulnerable --include-transitive` | No vulnerable packages reported |
| Secret scan (`SigningKey`/`Password`/`ApiKey` literals) | Only documented demo/test passwords found; no real key or connection secret |
| Docker/Testcontainers | Not verified (Docker unavailable) |

### New tests

`tests/ForensIQ.Tests/Endpoints/AuthEndpointsTests.cs` (6):

1. Register → verify → login → `/users/me`; refresh rotates cookies and access token; replaying the
   old refresh token returns 401 and revokes the replacement.
2. Refresh without the CSRF header or with a mismatched header returns 403 and does not consume the
   token; a valid request then succeeds.
3. Five wrong passwords return the generic 401; the sixth (correct) returns 423; an unknown email
   stays 401.
4. Forgot/reset consumes the token, rejects replay, rejects the old password, revokes existing
   refresh sessions, and accepts the new password.
5. Anonymous `/users/me` and `/workspaces` return 401; unknown routes 404; weak password and invalid
   email return 400 `application/problem+json` with field errors.
6. Duplicate registration returns the same message and no verification token for the existing
   account.

`tests/ForensIQ.Tests/Endpoints/WorkspaceAuthorizationTests.cs` (3):

1. A non-member receives 404 on all eight workspace routes (read, rename, members, role change,
   removal, invitation list/create/revoke), even when the target ids exist; a truly missing id also
   returns 404; nothing was modified.
2. An invited Investigator can read the workspace and members but receives 403 for rename, role
   change, member removal, invitation list/create/revoke; nothing was modified.
3. Invitation acceptance rejects a different signed-in email and replay; owner demotion/removal and
   self-demotion/removal return 400; final member roles are correct.

The endpoint tests no-op with an explanatory message when the connection environment variable is
absent, matching the Phase 2 schema-test convention. With LocalDB configured they run fully.

## Files added or changed

New:

- `src/ForensIQ.Api/Contracts/Auth/AuthContracts.cs`, `Contracts/Users/UserContracts.cs`,
  `Contracts/Workspaces/WorkspaceContracts.cs`
- `src/ForensIQ.Api/Validation/Validators.cs`, `Validation/ValidationFilter.cs`
- `src/ForensIQ.Api/Services/ServiceResult.cs`, `AuthService.cs`, `UserService.cs`,
  `WorkspaceService.cs`, `AccessTokenIssuer.cs`, `AuditService.cs`
- `src/ForensIQ.Api/Security/SecureTokens.cs`, `CurrentUser.cs`, `AuthCookieWriter.cs`
- `src/ForensIQ.Api/Controllers/ApiControllerBase.cs`, `AuthController.cs`, `UsersController.cs`,
  `WorkspacesController.cs`
- `src/ForensIQ.Core/Security/AuthenticationRules.cs`
- `src/ForensIQ.Core/Abstractions/IEmailSender.cs`, `Abstractions/EmailMessage.cs`,
  `Configuration/EmailOptions.cs`
- `src/ForensIQ.Infrastructure/Email/FileEmailDropSender.cs`
- `tests/ForensIQ.Tests/Infrastructure/TestHttp.cs`, `TestServiceOverrides.cs`,
  `tests/ForensIQ.Tests/Endpoints/AuthEndpointsTests.cs`, `WorkspaceAuthorizationTests.cs`
- `docs/PHASE_3_REPORT.md`

Updated:

- `src/ForensIQ.Api/DependencyInjection/ApiServiceCollectionExtensions.cs` (JWT, hasher, rate limit,
  DI, validators, claim mapping)
- `src/ForensIQ.Api/Program.cs` (authentication/authorization/rate limiter middleware order)
- `src/ForensIQ.Api/appsettings.json` (`Email`, `AuthPermitLimit`, JWT options)
- `src/ForensIQ.Infrastructure/DependencyInjection/InfrastructureServiceCollectionExtensions.cs`
  (email sender registration)
- `docs/ASSUMPTIONS.md` (Phase 3 decisions 54–71)
- `docs/AUTHORIZATION_MATRIX.md` (actual endpoint matrix and negative-test evidence)
- `docs/TRACEABILITY.md` (Phase 3 gate, workflow and cross-cutting status)

## Limitations and honest notes

- **Docker/Testcontainers remains unverified.** All SQL Server evidence is LocalDB.
- **No real email provider.** Messages are written to `Email:DropPath` (`App_Data/mail` by default)
  outside the web root; messages and tokens are never logged.
- **Plaintext verification/reset/invitation tokens are returned only in Development/Testing** to
  keep the prototype testable without a mailbox. Production responses omit them.
- **No password-change, email-change, MFA, account-deletion or ownership-transfer endpoints.**
  Ownership is immutable in Phase 3; transfer requires a later threat model.
- **Rate limiting is per-process and per client IP.** Behind a proxy, forwarded headers must be
  configured or all clients share one partition. Multi-instance deployments need a distributed
  limiter (Phase 9).
- **Refresh sessions have an absolute lifetime.** There is no sliding renewal; after the family
  expiry (1 or 7 days) the user must sign in again.
- **Notification delivery is in-app only.** Invitations create a notification row when the invited
  account already exists; no push/email notification is claimed.
- **Expired `UserTokens` and revoked `RefreshTokens` rows are retained.** No purge job exists yet;
  retention/cleanup is deferred to the Phase 9 hardening work. Rows are unusable after expiry or
  revocation.
- The frontend does not exist yet; Phase 8 will consume these endpoints. No UI behaviour is claimed.
- The working directory is not a git repository, so none of these changes are committed.

## Report export package

The separate documentation export was refreshed in this phase:
`docs/report-export.zip` (36 entries: schema, tables, four Mermaid ERDs, seed and difference
documents, and byte-identical copies of all entity classes, all Fluent configurations,
`AppDbContext` and the `InitialCreate` migration). `schema.sql` matches
`database/forensiq-schema.sql` by SHA-256.
