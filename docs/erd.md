# Entity relationship model (ERD)

Status: Phase 2. This document is the human-readable ERD. It is kept in sync with the EF Core model by
`tests/ForensIQ.Tests/Database/ErdDocumentationTests.cs`, which fails when a table or foreign key is
missing, extra, or renamed.

- **Tables:** 33 application tables plus `__EFMigrationsHistory` (EF Core bookkeeping).
- **Keys:** `int IDENTITY` primary keys, except `bigint` for append-only/high-volume tables
  (`AuditLogs`, `EvidenceCustodyLog`, `TimelineEvents`, `NormalizedArtifacts`).
- **Dates:** `datetime2(3)`, always UTC (`CreatedAtUtc`, `...AtUtc` columns).
- **Enums:** stored as strings with named `CHECK` constraints generated from the C# enum.
- **Users FKs:** every foreign key that references `Users` is `NO ACTION` (EF Core `Restrict`), so an
  account can never be deleted in a way that removes or nulls forensic history.
- **Delete rules:** `CASCADE` only along the case-owned hierarchy; all cross-aggregate references are
  `NO ACTION` to avoid SQL Server multiple-cascade-path conflicts and to keep audit history.

## Tables

| Table | Purpose |
|---|---|
| Users | Account, password hash, lockout and last-login state. Workspace role lives in WorkspaceMembers. |
| UserTokens | Single-use, hashed email-verification and password-reset tokens. |
| RefreshTokens | Rotating, hashed refresh-token families with reuse detection. |
| Workspaces | Personal or team tenancy boundary. |
| WorkspaceMembers | User role per workspace (Supervisor or Investigator). |
| WorkspaceInvitations | Single-use, expiring, hashed workspace invitations. |
| Notifications | In-app notifications with type, target entity and read state. |
| AuditLogs | Append-only workspace audit trail (`bigint` key). |
| Cases | Case metadata, status, priority, reference number, tags, soft delete, rowversion. |
| CaseAssignments | Investigator assignments to cases. |
| Evidence | Uploaded memory-image metadata, SHA-256, storage path, raw-dump deletion audit fields, soft delete. |
| EvidenceCustodyLog | Append-only chain-of-custody events (`bigint` key). |
| UploadSessions | Resumable chunked upload sessions. |
| AnalysisRuns | One Volatility attempt per evidence item, current stage, deletion outcome and scores. |
| PluginRuns | Per-plugin status, exit code, timing and row count. |
| AnalysisStageEvents | Per-run history of the five analysis stages (unique per run and stage). |
| AnalysisOutputs | Retained Volatility/normalized output files and their hashes. |
| NormalizedArtifacts | Normalized process/network/module artifacts (`bigint` key). |
| Investigations | Investigation aggregate, exactly one per case. |
| InvestigationNotes | Investigator notes attached to an investigation. |
| ForensicFindings | Findings with severity, deterministic/AI scores, verification state and rowversion. |
| FindingEvidence | Many-to-many link between findings and evidence with an artifact reference. |
| ScoreVersions | Immutable, explainable score history for runs and findings. |
| IocItems | Indicators of compromise for an investigation, unique by type and normalized value. |
| Timelines | One timeline per investigation. |
| TimelineEvents | Ordered timeline events, optionally linked to a finding (`bigint` key). |
| Reports | Report aggregate, review state and latest version number, rowversion. |
| ReportVersions | Immutable generated report versions (PDF path and SHA-256). |
| ReportFindings | Findings included in (or excluded from) a report version. |
| AiConversations | AI chat conversations scoped to a case and investigation. |
| AiMessages | Ordered AI chat messages with content hashes and evidence references. |
| AiOutboxRequests | Durable exactly-once AI submission outbox with idempotency key. |
| JobRecords | Durable background jobs with lease, retry and dead-letter state. |

## Foreign keys

| Constraint | Referencing table | Column | Principal table | Principal column | On delete |
|---|---|---|---|---|---|
| FK_AiConversations_Cases_CaseId | AiConversations | CaseId | Cases | Id | CASCADE |
| FK_AiConversations_Investigations_InvestigationId | AiConversations | InvestigationId | Investigations | Id | NO_ACTION |
| FK_AiConversations_Users_UserId | AiConversations | UserId | Users | Id | NO_ACTION |
| FK_AiMessages_AiConversations_AiConversationId | AiMessages | AiConversationId | AiConversations | Id | CASCADE |
| FK_AiOutboxRequests_AnalysisRuns_AnalysisRunId | AiOutboxRequests | AnalysisRunId | AnalysisRuns | Id | CASCADE |
| FK_AnalysisOutputs_AnalysisRuns_AnalysisRunId | AnalysisOutputs | AnalysisRunId | AnalysisRuns | Id | CASCADE |
| FK_AnalysisRuns_Evidence_EvidenceId | AnalysisRuns | EvidenceId | Evidence | Id | CASCADE |
| FK_AnalysisRuns_Users_InitiatedByUserId | AnalysisRuns | InitiatedByUserId | Users | Id | NO_ACTION |
| FK_AnalysisStageEvents_AnalysisRuns_AnalysisRunId | AnalysisStageEvents | AnalysisRunId | AnalysisRuns | Id | CASCADE |
| FK_AuditLogs_Users_UserId | AuditLogs | UserId | Users | Id | NO_ACTION |
| FK_AuditLogs_Workspaces_WorkspaceId | AuditLogs | WorkspaceId | Workspaces | Id | NO_ACTION |
| FK_CaseAssignments_Cases_CaseId | CaseAssignments | CaseId | Cases | Id | CASCADE |
| FK_CaseAssignments_Users_AssignedByUserId | CaseAssignments | AssignedByUserId | Users | Id | NO_ACTION |
| FK_CaseAssignments_Users_InvestigatorId | CaseAssignments | InvestigatorId | Users | Id | NO_ACTION |
| FK_Cases_Users_CreatedByUserId | Cases | CreatedByUserId | Users | Id | NO_ACTION |
| FK_Cases_Workspaces_WorkspaceId | Cases | WorkspaceId | Workspaces | Id | CASCADE |
| FK_Evidence_Cases_CaseId | Evidence | CaseId | Cases | Id | CASCADE |
| FK_Evidence_Users_UploadedByUserId | Evidence | UploadedByUserId | Users | Id | NO_ACTION |
| FK_EvidenceCustodyLog_Evidence_EvidenceId | EvidenceCustodyLog | EvidenceId | Evidence | Id | NO_ACTION |
| FK_EvidenceCustodyLog_Users_PerformedByUserId | EvidenceCustodyLog | PerformedByUserId | Users | Id | NO_ACTION |
| FK_FindingEvidence_Evidence_EvidenceId | FindingEvidence | EvidenceId | Evidence | Id | NO_ACTION |
| FK_FindingEvidence_ForensicFindings_ForensicFindingId | FindingEvidence | ForensicFindingId | ForensicFindings | Id | CASCADE |
| FK_ForensicFindings_AnalysisRuns_AnalysisRunId | ForensicFindings | AnalysisRunId | AnalysisRuns | Id | NO_ACTION |
| FK_ForensicFindings_Investigations_InvestigationId | ForensicFindings | InvestigationId | Investigations | Id | CASCADE |
| FK_ForensicFindings_Users_CreatedByUserId | ForensicFindings | CreatedByUserId | Users | Id | NO_ACTION |
| FK_ForensicFindings_Users_VerifiedByUserId | ForensicFindings | VerifiedByUserId | Users | Id | NO_ACTION |
| FK_InvestigationNotes_Investigations_InvestigationId | InvestigationNotes | InvestigationId | Investigations | Id | CASCADE |
| FK_InvestigationNotes_Users_AuthorUserId | InvestigationNotes | AuthorUserId | Users | Id | NO_ACTION |
| FK_Investigations_Cases_CaseId | Investigations | CaseId | Cases | Id | CASCADE |
| FK_Investigations_Users_CreatedByUserId | Investigations | CreatedByUserId | Users | Id | NO_ACTION |
| FK_IocItems_Investigations_InvestigationId | IocItems | InvestigationId | Investigations | Id | CASCADE |
| FK_IocItems_Users_CreatedByUserId | IocItems | CreatedByUserId | Users | Id | NO_ACTION |
| FK_JobRecords_Workspaces_WorkspaceId | JobRecords | WorkspaceId | Workspaces | Id | NO_ACTION |
| FK_NormalizedArtifacts_AnalysisRuns_AnalysisRunId | NormalizedArtifacts | AnalysisRunId | AnalysisRuns | Id | CASCADE |
| FK_Notifications_Users_UserId | Notifications | UserId | Users | Id | NO_ACTION |
| FK_Notifications_Workspaces_WorkspaceId | Notifications | WorkspaceId | Workspaces | Id | NO_ACTION |
| FK_PluginRuns_AnalysisRuns_AnalysisRunId | PluginRuns | AnalysisRunId | AnalysisRuns | Id | CASCADE |
| FK_RefreshTokens_Users_UserId | RefreshTokens | UserId | Users | Id | NO_ACTION |
| FK_ReportFindings_ForensicFindings_ForensicFindingId | ReportFindings | ForensicFindingId | ForensicFindings | Id | NO_ACTION |
| FK_ReportFindings_ReportVersions_ReportVersionId | ReportFindings | ReportVersionId | ReportVersions | Id | CASCADE |
| FK_Reports_Investigations_InvestigationId | Reports | InvestigationId | Investigations | Id | CASCADE |
| FK_Reports_Users_GeneratedByUserId | Reports | GeneratedByUserId | Users | Id | NO_ACTION |
| FK_Reports_Users_ReviewedByUserId | Reports | ReviewedByUserId | Users | Id | NO_ACTION |
| FK_ReportVersions_Reports_ReportId | ReportVersions | ReportId | Reports | Id | CASCADE |
| FK_ReportVersions_Users_GeneratedByUserId | ReportVersions | GeneratedByUserId | Users | Id | NO_ACTION |
| FK_ScoreVersions_AnalysisRuns_AnalysisRunId | ScoreVersions | AnalysisRunId | AnalysisRuns | Id | CASCADE |
| FK_ScoreVersions_ForensicFindings_ForensicFindingId | ScoreVersions | ForensicFindingId | ForensicFindings | Id | NO_ACTION |
| FK_TimelineEvents_ForensicFindings_ForensicFindingId | TimelineEvents | ForensicFindingId | ForensicFindings | Id | NO_ACTION |
| FK_TimelineEvents_Timelines_TimelineId | TimelineEvents | TimelineId | Timelines | Id | CASCADE |
| FK_Timelines_Investigations_InvestigationId | Timelines | InvestigationId | Investigations | Id | CASCADE |
| FK_Timelines_Users_CreatedByUserId | Timelines | CreatedByUserId | Users | Id | NO_ACTION |
| FK_UploadSessions_Evidence_EvidenceId | UploadSessions | EvidenceId | Evidence | Id | CASCADE |
| FK_UploadSessions_Users_CreatedByUserId | UploadSessions | CreatedByUserId | Users | Id | NO_ACTION |
| FK_UserTokens_Users_UserId | UserTokens | UserId | Users | Id | NO_ACTION |
| FK_WorkspaceInvitations_Users_AcceptedByUserId | WorkspaceInvitations | AcceptedByUserId | Users | Id | NO_ACTION |
| FK_WorkspaceInvitations_Users_InvitedByUserId | WorkspaceInvitations | InvitedByUserId | Users | Id | NO_ACTION |
| FK_WorkspaceInvitations_Workspaces_WorkspaceId | WorkspaceInvitations | WorkspaceId | Workspaces | Id | CASCADE |
| FK_WorkspaceMembers_Users_InvitedByUserId | WorkspaceMembers | InvitedByUserId | Users | Id | NO_ACTION |
| FK_WorkspaceMembers_Users_UserId | WorkspaceMembers | UserId | Users | Id | NO_ACTION |
| FK_WorkspaceMembers_Workspaces_WorkspaceId | WorkspaceMembers | WorkspaceId | Workspaces | Id | CASCADE |
| FK_Workspaces_Users_OwnerId | Workspaces | OwnerId | Users | Id | NO_ACTION |

## Search and list indexes

| Index | Table | Columns | Unique | Filter |
|---|---|---|---|---|
| IX_Cases_Title | Cases | Title | no | — |
| IX_Cases_WorkspaceId_CaseStatus_UpdatedAtUtc | Cases | WorkspaceId, CaseStatus, UpdatedAtUtc DESC | no | — |
| IX_Cases_UpdatedAtUtc | Cases | UpdatedAtUtc DESC | no | — |
| UX_Cases_WorkspaceId_CaseNumber | Cases | WorkspaceId, CaseNumber | yes | — |
| UX_Cases_WorkspaceId_ReferenceNumber | Cases | WorkspaceId, ReferenceNumber | yes | `[ReferenceNumber] IS NOT NULL` |
| IX_Evidence_FileName | Evidence | FileName | no | — |
| IX_Evidence_IntegrityHash | Evidence | IntegrityHash | no | — |
| IX_Notifications_UserId_IsRead_CreatedAtUtc | Notifications | UserId, IsRead, CreatedAtUtc DESC | no | — |
| UX_AnalysisStageEvents_AnalysisRunId_Stage | AnalysisStageEvents | AnalysisRunId, Stage | yes | — |

Prefix search uses these B-tree indexes (`LIKE 'term%'`). There is **no full-text catalog** in the
prototype, so infix search and fuzzy matching are not supported and are documented as a limitation in
`docs/DATABASE.md`.

## Relationship diagram (core hierarchy)

```mermaid
erDiagram
    Users ||--o{ Workspaces : owns
    Users ||--o{ WorkspaceMembers : joins
    Workspaces ||--o{ WorkspaceMembers : contains
    Workspaces ||--o{ Cases : contains
    Cases ||--o{ CaseAssignments : assigned
    Cases ||--o{ Evidence : has
    Cases ||--|| Investigations : opens
    Evidence ||--o{ UploadSessions : uploaded_via
    Evidence ||--o{ AnalysisRuns : analysed_by
    Evidence ||--o{ EvidenceCustodyLog : custody
    AnalysisRuns ||--o{ PluginRuns : runs
    AnalysisRuns ||--o{ AnalysisStageEvents : stages
    AnalysisRuns ||--o{ AnalysisOutputs : produces
    AnalysisRuns ||--o{ NormalizedArtifacts : normalises
    AnalysisRuns ||--o| AiOutboxRequests : correlates
    Investigations ||--o{ InvestigationNotes : notes
    Investigations ||--o{ ForensicFindings : finds
    Investigations ||--o{ IocItems : indicators
    Investigations ||--|| Timelines : timelines
    Investigations ||--o{ Reports : reports
    Timelines ||--o{ TimelineEvents : events
    ForensicFindings ||--o{ FindingEvidence : references
    Evidence ||--o{ FindingEvidence : cited_by
    ForensicFindings ||--o{ ScoreVersions : scored
    ForensicFindings ||--o{ TimelineEvents : explains
    ForensicFindings ||--o{ ReportFindings : included_in
    Reports ||--o{ ReportVersions : versions
    ReportVersions ||--o{ ReportFindings : lists
    Cases ||--o{ AiConversations : chats
    AiConversations ||--o{ AiMessages : messages
    Users ||--o{ Notifications : receives
    Workspaces ||--o{ AuditLogs : audits
    Workspaces ||--o{ JobRecords : jobs
```
