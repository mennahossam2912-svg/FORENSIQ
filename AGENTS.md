# ForensIQ — permanent engineering rules

ForensIQ is a graduation-project, AI-assisted memory-forensics platform. The product is free: **no plans, credits, quotas tied to money, pricing, payments, or billing code**.

## Source of truth
- The build brief in `docs/BUILD_BRIEF.md` and the decisions in `docs/ASSUMPTIONS.md` are binding.
- Re-read `docs/BUILD_BRIEF.md` and `docs/ASSUMPTIONS.md` at the start of every phase.
- Do not invent requirements. When something is unclear, choose the safest option, record it in `docs/ASSUMPTIONS.md`, and continue.
- Never claim a feature is complete because a page, button, mock response, or chart exists. Completion requires end-to-end behaviour against the backend/database plus tests.
- Never fabricate build, test, or measurement results. Record "not verified" where true.

## Security (non-negotiable)
- No secrets in source, config committed to git, frontend bundles, Docker images, logs, or CI output. Use environment variables / User Secrets. Commit only `.env.example` with placeholders.
- Deny by default: the fallback authorization policy requires an authenticated user. Anonymous endpoints are an explicit allow-list (auth register/login/refresh, health, token-based verification/reset).
- Enforce object-level authorization on the server for every workspace/case/evidence/run/finding/report operation. Return 404 where existence would leak across tenants.
- DTOs only at the API boundary; never bind or expose EF entities. FluentValidation on every request model.
- EF Core parameterized LINQ only. No string-built SQL.
- Evidence is hostile bytes: streamed upload, server-side random names, allow-listed extensions + format sanity checks, stored outside the web root, never executed, SHA-256 computed while streaming.
- All forensic, AI, and user-provided text is untrusted. Escape on output; never use unsafe HTML. Sanitize any Markdown.
- AI output is advisory. Validate it against the contract schema, validate evidence references, store provenance, and never auto-confirm a finding.
- Raw memory dumps are deleted in a `finally` block when the Volatility attempt reaches a terminal state. Record deletion outcome honestly; never claim secure overwrite where storage cannot guarantee it.
- No billing, plan, credit, subscription, or payment functionality.

## Engineering quality
- Keep controllers thin. Business logic lives in application services; Core has no infrastructure dependencies.
- Pagination on every list endpoint; hard max page size 100. `AsNoTracking()` for reads, projections, `CancellationToken` through async paths.
- No `.Result` / `.Wait()`. No N+1. Bulk operations in batches.
- Add a package only with a documented purpose. Prefer the framework.
- Build warnings are errors. Run `dotnet build`, `dotnet test`, frontend build/tests, and security checks at the end of every phase.
- After each phase: report files changed, what works, test evidence, mocks/limitations, and anything needing attention. Stop for approval before the next phase.
