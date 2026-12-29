# Authorization matrix

Updated: Phase 5. Every new endpoint must be added here in the same phase it is created, with its
anonymous/authenticated status, required role and object-level ownership rule.

## Global rules

- Fallback policy: authenticated user required. Endpoints without explicit metadata still require a
  valid JWT.
- Anonymous endpoints are an explicit allow-list. Anything not listed below is authenticated.
- Unknown routes return 404 before authorization.
- Cross-workspace or non-owned resources return 404, not 403, so existence never leaks across
  tenants. 403 is only returned to a confirmed member who lacks the required role.
- Services resolve membership before checking role (`WorkspaceAccessService`); controllers only
  translate the resulting status code into RFC 7807.

## Anonymous allow-list

Only the actions below carry `[AllowAnonymous]`. They are all rate limited by the `auth` policy
(per client address) except the health endpoints, which are exempt from the global limiter.

| Method | Route | Notes |
|---|---|---|
| GET | `/health/live` | No database dependency. |
| GET | `/health/ready` | Ready-tagged checks only; no detail leakage. |
| POST | `/api/v1/auth/register` | Generic 202 response; never reveals whether an email exists. |
| POST | `/api/v1/auth/login` | Generic 401; 423 while locked out. |
| POST | `/api/v1/auth/refresh` | Requires the refresh cookie plus the `X-CSRF-Token` double-submit header. |
| POST | `/api/v1/auth/logout` | Idempotent; requires CSRF only when a refresh cookie is presented. |
| POST | `/api/v1/auth/verify-email` | Single-use, hashed, 24-hour token. |
| POST | `/api/v1/auth/forgot-password` | Generic 200; never reveals whether an account exists. |
| POST | `/api/v1/auth/reset-password` | Single-use, hashed, one-hour token; revokes all refresh sessions. |

## Authenticated endpoints

| Method | Route | Required role | Object-level rule | Notes |
|---|---|---|---|---|
| GET | `/api/v1/system/info` | Any authenticated user | — | Version/environment/time only. |
| GET | `/api/v1/users/me` | Any authenticated user | Own profile only (`sub` claim) | — |
| PUT | `/api/v1/users/me` | Any authenticated user | Own profile only (`sub` claim) | Display name only. |
| GET | `/api/v1/workspaces` | Any authenticated user | Only active memberships of the caller | Paged, max 100. |
| POST | `/api/v1/workspaces` | Any authenticated user | Creator becomes owner + Supervisor | Creates a Team workspace. |
| GET | `/api/v1/workspaces/{workspaceId}` | Workspace member | Non-member → 404 | — |
| PUT | `/api/v1/workspaces/{workspaceId}` | Owner or Supervisor | Non-member → 404; other member → 403 | Renames the workspace. |
| GET | `/api/v1/workspaces/{workspaceId}/members` | Workspace member | Non-member → 404 | Paged, max 100. |
| PUT | `/api/v1/workspaces/{workspaceId}/members/{userId}/role` | Owner or Supervisor | Non-member → 404; other member → 403; unknown target → 404; owner target → 400; self-demotion → 400 | Supervisor/Investigator only. |
| DELETE | `/api/v1/workspaces/{workspaceId}/members/{userId}` | Owner or Supervisor | Non-member → 404; other member → 403; unknown target → 404; owner → 400; self → 400 | Soft-deactivates the membership. |
| GET | `/api/v1/workspaces/{workspaceId}/invitations` | Owner or Supervisor | Non-member → 404; other member → 403 | Pending, unexpired invitations only. |
| POST | `/api/v1/workspaces/{workspaceId}/invitations` | Owner or Supervisor | Non-member → 404; other member → 403; existing active member → 409 | Single-use, hashed, 7-day token bound to the email. |
| DELETE | `/api/v1/workspaces/{workspaceId}/invitations/{invitationId}` | Owner or Supervisor | Non-member → 404; other member → 403; invitation outside the workspace → 404; accepted → 409 | Revokes a pending invitation. |
| POST | `/api/v1/workspaces/invitations/accept` | Any authenticated user | The signed-in account's email must equal the invitation email | Generic 400 for missing/expired/revoked/used/mismatched. |
| GET | `/api/v1/cases` | Any authenticated user | Supervisors: every case in supervised workspaces. Investigators: only actively assigned cases (plus own creations). `workspaceId` for a non-member → 404 | Paged, max 100; filters/search/sort are whitelisted. |
| POST | `/api/v1/cases` | Workspace Supervisor | Non-member → 404; Investigator → 403 | Creates a case; only active Investigators may be initial assignees. |
| GET | `/api/v1/cases/{caseId}` | Case reader | Non-member, or investigator without an active assignment → 404 | — |
| PUT | `/api/v1/cases/{caseId}` | Workspace Supervisor | Non-member → 404; Investigator → 403 | Requires the current `rowVersion`; stale → 409. |
| PATCH | `/api/v1/cases/{caseId}/status` | Workspace Supervisor | Non-member → 404; Investigator → 403 | Transitions are whitelisted; invalid or same status → 409. Closing sets `closedAtUtc`. |
| DELETE | `/api/v1/cases/{caseId}` | Workspace Supervisor | Non-member → 404; Investigator → 403 | Soft delete; the case disappears from reads. |
| POST | `/api/v1/cases/{caseId}/assignments` | Workspace Supervisor | Non-member → 404; Investigator → 403; target not an active Investigator → 400; already assigned → 409 | Re-activates a previously revoked assignment. |
| DELETE | `/api/v1/cases/{caseId}/assignments/{investigatorId}` | Workspace Supervisor | Non-member → 404; Investigator → 403; assignment absent → 404 | Revokes the active assignment. |
| GET | `/api/v1/cases/{caseId}/history` | Case reader | Non-member, or investigator without an active assignment → 404 | Paged audit projection; optional action filter. |
| GET | `/api/v1/workspaces/{workspaceId}/history` | Workspace member | Non-member → 404 | Any active member may read the change log; optional entity/action filter. |
| GET | `/api/v1/dashboard/summary` | Any authenticated user | Counts and recent items are scoped by the caller's workspace roles | Metrics without a backend are listed in `unavailableMetrics`, not faked. |
| GET | `/api/v1/cases/{caseId}/evidence` | Case reader | Non-member/unassigned investigator → 404 | Paged, max 100; `includeDeleted=true` is Supervisor-only (403 otherwise). |
| POST | `/api/v1/cases/{caseId}/evidence/uploads` | Case writer: Supervisor or assigned Investigator | Non-member/unassigned → 404 | Starts a resumable upload with server-generated storage name. |
| GET | `/api/v1/evidence/uploads/{sessionId}` | Upload creator | Non-creator, outsider and non-member → 404 | Reveals real chunk progress only. |
| POST | `/api/v1/evidence/uploads/{sessionId}/chunks` | Upload creator | Non-creator → 404; closed/expired → 409 | Multipart `index` + `chunk`; exact sequential length required. |
| POST | `/api/v1/evidence/uploads/{sessionId}/complete` | Upload creator | Non-creator → 404; closed → 409; incomplete/hash mismatch → 422 | Computes SHA-256 server-side before accepting. |
| DELETE | `/api/v1/evidence/uploads/{sessionId}` | Upload creator | Non-creator → 404; closed → 409 | Aborts the session and removes partial bytes. |
| GET | `/api/v1/evidence/{evidenceId}` | Case reader | Non-member/unassigned → 404 | Detail plus latest session and five recent custody rows. |
| POST | `/api/v1/evidence/{evidenceId}/verify` | Supervisor or uploader | Non-member/unassigned → 404; other case member → 403; deleted raw dump → 409 | Re-hashes the stored bytes; mismatch → 422 and `Rejected`. |
| GET | `/api/v1/evidence/{evidenceId}/download` | Case reader | Non-member/unassigned → 404; deleted/rejected/failed or removed raw dump → 409 | Streams original bytes with range support; records custody. |
| GET | `/api/v1/evidence/{evidenceId}/custody` | Case reader | Non-member/unassigned → 404 | Append-only history; paged, max 100. |
| DELETE | `/api/v1/evidence/{evidenceId}` | Supervisor or uploader | Non-member/unassigned → 404; other case member → 403 | Metadata soft delete only; does not delete raw bytes. |
| POST | `/api/v1/evidence/{evidenceId}/raw-dump/deletion` | Supervisor or uploader | Non-member/unassigned → 404; other case member → 403 | Explicit honest deletion; idempotent; records outcome/method/verification. |

## Not yet exposed

| Phase | Route area | Planned rule |
|---|---|---|
| 6 | `/api/v1/runs/*` | Run → case → workspace. |
| 7 | `/api/v1/findings/*`, `/reports/*`, `/ai/*` | Finding/report → case; confirmation audited. |

## Negative-test evidence

`tests/ForensIQ.Tests/Endpoints/AuthEndpointsTests.cs`,
`tests/ForensIQ.Tests/Endpoints/WorkspaceAuthorizationTests.cs`,
`tests/ForensIQ.Tests/Endpoints/CaseEndpointsTests.cs` and
`tests/ForensIQ.Tests/Endpoints/EvidenceEndpointsTests.cs` cover:

1. Anonymous request to a protected route → 401 (`/api/v1/users/me`, `/api/v1/workspaces`).
2. Non-member request to every workspace route → 404, including an existing target member id.
3. Investigator (confirmed member) on supervisor-only actions → 403 for update, role change,
   removal, invitation list/create/revoke.
4. Correct owner/supervisor → success (workspace read, member list, invitation management).
5. Malformed password/email → 400 `application/problem+json` with field errors.
6. Refresh without the CSRF header or with a mismatched header → 403; the token is not consumed.
7. Rotated refresh token reuse → 401 and the replacement token is unusable (family revoked).
8. Password reset revokes existing refresh sessions and the reset token cannot be replayed.
9. Invitation use by a different email → generic 400; replay → 400; owner demotion/removal → 400.
10. Five failed logins → 423 for the correct password; unknown email stays 401.
11. Duplicate registration returns the same 202 message and no token for the existing account.
12. Non-member and unassigned-investigator probes on every case route (read, edit, status, delete,
    assign, unassign, history) → 404; an unassigned investigator can read the workspace change log
    but not the case history.
13. Investigator (confirmed member) on supervisor-only case actions → 403 for create, edit, status,
    delete, assign and unassign.
14. Invalid lifecycle transition → 409; stale `rowVersion` → 409; duplicate reference number → 409.
15. Assignment target must be an active Investigator → 400; duplicate active assignment → 409;
    after revocation the investigator loses read access.
16. Investigator case list is scoped to active assignments; supervisor list includes the whole
    workspace; foreign `workspaceId` scope → 404; `pageSize=500` → 400.
17. Dashboard counts are role-scoped and unavailable evidence/finding metrics are reported instead
    of fabricated numbers.
18. Anonymous probes to every Phase 5 evidence route → 401; outsider and unassigned-investigator
    probes → 404; an assigned non-uploader gets 404 on session routes and 403 on verify/delete/raw-dump
    deletion; the uploader or Supervisor succeeds.
19. Replayed chunks, out-of-order chunks, incomplete completion, wrong client hash and closed sessions
    return the documented 409/422 statuses without corrupting the stored bytes.
20. Raw-dump deletion by an outsider → 404, repeat deletion is idempotent, and the forced sweep records
    the terminal-run deletion on evidence and custody.

SQL Server-backed endpoint tests are skipped (no-op) unless
`FORENSIQ_TEST_SQLSERVER_CONNECTION` is set; see `docs/PHASE_5_REPORT.md` for the run evidence.
