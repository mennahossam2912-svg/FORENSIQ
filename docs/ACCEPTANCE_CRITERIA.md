# Acceptance criteria

A feature is complete only when all of the following are true:

1. Its API and object-level authorization behaviour work.
2. Its data is persisted correctly in SQL Server.
3. Its UI reads and updates real backend data (no static production-looking values).
4. It has relevant automated tests (happy path + 401/403/404/409/422 + IDOR negatives where applicable).
5. Its errors, partial states, and retries are visible and recoverable.
6. Its behaviour and limitations are documented.

Phase gates additionally require:
- `dotnet build` and `dotnet test` pass with zero errors and zero new warnings.
- Frontend build/lint/type-check/tests pass (from Phase 8).
- Secrets scan and vulnerable-package scans are reported.
- `docs/ASSUMPTIONS.md`, `docs/ARCHITECTURE.md`, `docs/DATABASE.md`, `docs/SECURITY.md`, and `docs/PERFORMANCE.md` are current.
- Any unverified item is explicitly marked "not verified" with the reason.

## Final definition of done
The full workflow works from the UI against the real backend and SQL Server with mock Volatility/AI: register/login, create/assign case, chunked upload, analysis, normalization, one AI call, scoring, finding review, timeline, reports, history. Raw dump deletion is tested for success/failure/cancel. No billing exists. Integrations switch to real by configuration only. All tests/CI pass; no secrets; performance measured; docs complete.
