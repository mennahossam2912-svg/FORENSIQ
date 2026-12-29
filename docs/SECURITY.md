# Security

Status: Phase 5 backend. This is a control checklist, not a claim that every control is complete.

## Implemented in Phase 1
- Deny-by-default authorization is configured (fallback policy requires an authenticated user); only `/health/live`, `/health/ready` and future auth endpoints are explicitly anonymous.
- Unknown routes return 404 before authorization, so unauthenticated clients cannot distinguish "route does not exist" from an authorization failure on an existing route.
- Strict CORS: explicit origins from configuration, credentials allowed, no wildcard; http origins are accepted only for loopback development.
- Security headers: CSP, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy`, `Cross-Origin-Resource-Policy`, `Cross-Origin-Opener-Policy`, `Cache-Control: no-store` for API/health responses.
- Correlation IDs: client value accepted only when it matches `[A-Za-z0-9._-]{1,64}`, otherwise replaced; echoed on every response and in structured logs.
- Global `ProblemDetails` exception handler; no stack traces, exception types or internal messages to clients. Validation/status errors use the same envelope.
- Rate limiting per client address (300/minute default, configurable) with `Retry-After`; health endpoints exempt. Auth-specific limits and lockout follow in Phase 3.
- JWT options validated at startup (key length >= 32 bytes, issuer/audience required, clock skew bounded); bearer tokens are not stored by the handler.
- Connection string and JWT key never committed; `.env.example` has placeholders only; startup fails when required secrets are absent.
- Evidence storage abstraction resolves paths under a configured root and rejects rooted paths and traversal.
- Health responses expose only check names, statuses and timings; exception details are never included.
- HSTS and HTTPS redirection are enabled in Production; local Compose is Development over HTTP and expects a TLS-terminating proxy in real deployments.
- Response compression is enabled for JSON/problem+json; security-sensitive values are not returned in bodies.

## Phase 5 evidence controls

- Every evidence endpoint requires authentication and re-resolves case membership/assignment;
  outsiders and unassigned investigators receive 404, an assigned non-uploader receives 403 for
  mutation, and only the uploader or a Supervisor may change evidence or session state.
- Uploads are streamed to server-generated random names under a protected root; client names are
  sanitised for display only. Extension allow-list, executable-extension deny list, size/chunk limits
  and session TTL are validated configuration.
- Chunk writes are sequential and exact-length; a failure truncates to the previous byte length.
  SHA-256 is computed server-side by streaming; an optional client hash is advisory and mismatch
  rejects the upload. No evidence bytes or client hashes are logged.
- Custody and audit writes are append-only and share the same unit of work as the state change.
  Deletion records outcome, method and verification on evidence, the optional run, custody and audit.
- The sweep uses a durable `JobRecords` lease and is single-instance in this prototype. Failed sweeps
  are retried up to five attempts then dead-lettered; a failure never becomes a false success.

## Implemented in Phases 3–4
- Auth endpoints, lockout, refresh rotation, CSRF header and email verification/reset tokens.
- Object-level workspace/case authorization handlers and negative IDOR tests.

## Planned / not yet complete
- Encryption/key destruction: no provider exists yet. Phase 5 records honest file-system deletion
  outcomes and explicitly refuses to claim secure overwrite; a later provider must be introduced with
  its own verification evidence before any stronger wording is used.
- AI schema/reference validation, provenance, prompt-injection controls, SSRF-safe clients (Phase 6–7).
- Report versioning/approval and export auditing (Phase 7).
- Backup/restore, retention policies, full vulnerability scans, CSP verification (Phase 9–10).


## Password helper (frontend, Phase 4 slice)

- Register and Reset Password include a frontend-only "Suggest a strong password" helper.
- Generation uses browser CSPRNG (`crypto.getRandomValues`) with rejection sampling; `Math.random` is not used. Default length is 20; generated values include upper/lower/digit/symbol classes and exclude look-alikes (`O`, `0`, `l`, `1`, `I`).
- The helper fills password and confirm fields client-side, can reveal the generated value once, and offers copy-to-clipboard with an accessible confirmation. It displays: "Save it in your password manager. It is not stored anywhere else."
- The generated password is **not** logged, **not** written to localStorage/sessionStorage, **not** sent to analytics, and is only transmitted as the normal registration/reset form submission to the existing auth API.
- The helper does **not** weaken server rules: server still requires 12-128 chars and >=3 character classes (`AuthenticationRules` / password validators). Frontend checklist/strength indicator mirrors these real rules.
- Autocomplete attributes are set (`name`, `email`, `new-password`); paste is not blocked.
