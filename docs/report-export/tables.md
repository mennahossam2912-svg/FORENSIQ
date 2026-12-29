# ForensIQ database tables

Generated from the applied `InitialCreate` migration against SQL Server / LocalDB. The
authoritative deployment script is [`schema.sql`](schema.sql); the relationship summary is
[`../erd.md`](../erd.md).

33 application tables. **Bold** table names mark the 14 core domain classes from the report
scope; the other 19 are supporting tables. `__EFMigrationsHistory` is EF Core bookkeeping and
is omitted.

Conventions: `datetime2(3)` values are UTC; enums are stored as strings with CHECK constraints;
`int IDENTITY` is used except for `AuditLogs`, `EvidenceCustodyLog`, `TimelineEvents` and
`NormalizedArtifacts`, which use `bigint IDENTITY`.

## Identity and tenancy

### **Users**

Core domain table. Application accounts, password hashes, lockout and verification state.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `Name` | nvarchar(200) | NO |  |
| `Email` | nvarchar(320) | NO |  |
| `PasswordHash` | nvarchar(512) | NO |  |
| `IsEmailVerified` | bit | NO |  |
| `EmailVerifiedAtUtc` | datetime2(3) | YES |  |
| `IsActive` | bit | NO | `(CONVERT([bit],(1)))` |
| `AccessFailedCount` | int | NO | `((0))` |
| `LockoutEndUtc` | datetime2(3) | YES |  |
| `LastLoginAtUtc` | datetime2(3) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_Users` (`Id`)

**Foreign keys:** none.

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_Users_AccessFailedCount` | `([AccessFailedCount]>=(0))` |
| `CK_Users_Email_NotBlank` | `(len([Email])>(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `UX_Users_Email` | `Email` |  | YES |  |

### UserTokens

Supporting table. Single-use, hashed email-verification and password-reset tokens.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `UserId` | int | NO |  |
| `Purpose` | nvarchar(32) | NO |  |
| `TokenHash` | nvarchar(128) | NO |  |
| `ExpiresAtUtc` | datetime2(3) | NO |  |
| `ConsumedAtUtc` | datetime2(3) | YES |  |
| `CreatedByIp` | nvarchar(45) | YES |  |
| `ConsumedByIp` | nvarchar(45) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_UserTokens` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_UserTokens_Users_UserId` | `UserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_UserTokens_Purpose` | `([Purpose]='PasswordReset' OR [Purpose]='EmailVerification')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_UserTokens_UserId_Purpose` | `UserId`, `Purpose` |  | NO |  |
| `UX_UserTokens_TokenHash` | `TokenHash` |  | YES |  |

### RefreshTokens

Supporting table. Rotating, hashed refresh tokens with reuse detection.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `UserId` | int | NO |  |
| `FamilyId` | uniqueidentifier | NO |  |
| `TokenHash` | nvarchar(128) | NO |  |
| `ReplacedByTokenHash` | nvarchar(128) | YES |  |
| `ExpiresAtUtc` | datetime2(3) | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `RevokedAtUtc` | datetime2(3) | YES |  |
| `CreatedByIp` | nvarchar(45) | YES |  |
| `RevokedByIp` | nvarchar(45) | YES |  |
| `UserAgent` | nvarchar(512) | YES |  |
| `IsReuseDetected` | bit | NO |  |

**Primary key:** `PK_RefreshTokens` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_RefreshTokens_Users_UserId` | `UserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:** none.

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_RefreshTokens_UserId_FamilyId` | `UserId`, `FamilyId` |  | NO |  |
| `UX_RefreshTokens_TokenHash` | `TokenHash` |  | YES |  |

### Workspaces

Supporting table. Tenant boundary for cases, evidence and members.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `Name` | nvarchar(200) | NO |  |
| `WorkspaceType` | nvarchar(32) | NO |  |
| `OwnerId` | int | NO |  |
| `IsDeleted` | bit | NO | `(CONVERT([bit],(0)))` |
| `DeletedAtUtc` | datetime2(3) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_Workspaces` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_Workspaces_Users_OwnerId` | `OwnerId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_Workspaces_WorkspaceType` | `([WorkspaceType]='Team' OR [WorkspaceType]='Personal')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_Workspaces_OwnerId` | `OwnerId` |  | NO |  |

### WorkspaceMembers

Supporting table. Workspace membership and Supervisor/Investigator role.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `WorkspaceId` | int | NO |  |
| `UserId` | int | NO |  |
| `Role` | nvarchar(32) | NO |  |
| `InvitedByUserId` | int | YES |  |
| `JoinedAtUtc` | datetime2(3) | NO |  |
| `IsActive` | bit | NO | `(CONVERT([bit],(1)))` |

**Primary key:** `PK_WorkspaceMembers` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_WorkspaceMembers_Users_InvitedByUserId` | `InvitedByUserId` | `Users`(`Id`) | NO_ACTION |
| `FK_WorkspaceMembers_Users_UserId` | `UserId` | `Users`(`Id`) | NO_ACTION |
| `FK_WorkspaceMembers_Workspaces_WorkspaceId` | `WorkspaceId` | `Workspaces`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_WorkspaceMembers_Role` | `([Role]='Supervisor' OR [Role]='Investigator')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_WorkspaceMembers_InvitedByUserId` | `InvitedByUserId` |  | NO |  |
| `IX_WorkspaceMembers_UserId` | `UserId` |  | NO |  |
| `UX_WorkspaceMembers_WorkspaceId_UserId` | `WorkspaceId`, `UserId` |  | YES |  |

### WorkspaceInvitations

Supporting table. Single-use, expiring, hashed invitations to a workspace.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `WorkspaceId` | int | NO |  |
| `Email` | nvarchar(320) | NO |  |
| `Role` | nvarchar(32) | NO |  |
| `TokenHash` | nvarchar(128) | NO |  |
| `InvitedByUserId` | int | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `ExpiresAtUtc` | datetime2(3) | NO |  |
| `AcceptedAtUtc` | datetime2(3) | YES |  |
| `AcceptedByUserId` | int | YES |  |
| `RevokedAtUtc` | datetime2(3) | YES |  |

**Primary key:** `PK_WorkspaceInvitations` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_WorkspaceInvitations_Users_AcceptedByUserId` | `AcceptedByUserId` | `Users`(`Id`) | NO_ACTION |
| `FK_WorkspaceInvitations_Users_InvitedByUserId` | `InvitedByUserId` | `Users`(`Id`) | NO_ACTION |
| `FK_WorkspaceInvitations_Workspaces_WorkspaceId` | `WorkspaceId` | `Workspaces`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_WorkspaceInvitations_Role` | `([Role]='Supervisor' OR [Role]='Investigator')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_WorkspaceInvitations_AcceptedByUserId` | `AcceptedByUserId` |  | NO |  |
| `IX_WorkspaceInvitations_InvitedByUserId` | `InvitedByUserId` |  | NO |  |
| `IX_WorkspaceInvitations_WorkspaceId_Email` | `WorkspaceId`, `Email` |  | NO |  |
| `UX_WorkspaceInvitations_TokenHash` | `TokenHash` |  | YES |  |

### Notifications

Supporting table. In-app notifications with typed navigation targets and read state.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `UserId` | int | NO |  |
| `WorkspaceId` | int | YES |  |
| `Type` | nvarchar(40) | NO |  |
| `Title` | nvarchar(200) | NO |  |
| `Body` | nvarchar(2000) | NO |  |
| `TargetType` | nvarchar(50) | YES |  |
| `TargetId` | nvarchar(100) | YES |  |
| `IsRead` | bit | NO | `(CONVERT([bit],(0)))` |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `ReadAtUtc` | datetime2(3) | YES |  |

**Primary key:** `PK_Notifications` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_Notifications_Users_UserId` | `UserId` | `Users`(`Id`) | NO_ACTION |
| `FK_Notifications_Workspaces_WorkspaceId` | `WorkspaceId` | `Workspaces`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_Notifications_Type` | `([Type]='WorkspaceEvent' OR [Type]='System' OR [Type]='ReportReviewRequested' OR [Type]='InvitationReceived' OR [Type]='AnalysisFailed' OR [Type]='AnalysisCompletedWithWarnings' OR [Type]='AnalysisCompleted')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_Notifications_UserId_IsRead_CreatedAtUtc` | `UserId`, `IsRead`, `CreatedAtUtc` |  | NO |  |
| `IX_Notifications_WorkspaceId` | `WorkspaceId` |  | NO |  |

### AuditLogs

Supporting table. Append-only workspace audit trail (trigger-protected).

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | bigint IDENTITY | NO |  |
| `WorkspaceId` | int | YES |  |
| `UserId` | int | YES |  |
| `AuditAction` | nvarchar(40) | NO |  |
| `EntityType` | nvarchar(100) | NO |  |
| `EntityId` | nvarchar(100) | YES |  |
| `CorrelationId` | nvarchar(100) | YES |  |
| `IpAddress` | nvarchar(45) | YES |  |
| `UserAgent` | nvarchar(512) | YES |  |
| `DetailsJson` | nvarchar(max) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_AuditLogs` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_AuditLogs_Users_UserId` | `UserId` | `Users`(`Id`) | NO_ACTION |
| `FK_AuditLogs_Workspaces_WorkspaceId` | `WorkspaceId` | `Workspaces`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_AuditLogs_AuditAction` | `([AuditAction]='WorkspaceMemberRemoved' OR [AuditAction]='WorkspaceMemberAdded' OR [AuditAction]='WorkspaceCreated' OR [AuditAction]='UserRegistered' OR [AuditAction]='UserPasswordReset' OR [AuditAction]='UserLoggedOut' OR [AuditAction]='UserLoggedIn' OR [AuditAction]='UserEmailVerified' OR [AuditAction]='TokenRefreshed' OR [AuditAction]='ReportReviewed' OR [AuditAction]='ReportGenerated' OR [AuditAction]='ReportExported' OR [AuditAction]='InvitationSent' OR [AuditAction]='InvitationAccepted' OR [AuditAction]='FindingVerified' OR [AuditAction]='FindingReopened' OR [AuditAction]='EvidenceVerified' OR [AuditAction]='EvidenceUploaded' OR [AuditAction]='EvidenceDownloaded' OR [AuditAction]='EvidenceDeleted' OR [AuditAction]='CaseUpdated' OR [AuditAction]='CaseDeleted' OR [AuditAction]='CaseCreated' OR [AuditAction]='CaseClosed' OR [AuditAction]='CaseAssigned' OR [AuditAction]='AnalysisStarted' OR [AuditAction]='AnalysisFailed' OR [AuditAction]='AnalysisCompleted' OR [AuditAction]='AiQuestionAsked' OR [AuditAction]='AiCorrelationSubmitted' OR [AuditAction]='AccessDenied')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_AuditLogs_UserId_CreatedAtUtc` | `UserId`, `CreatedAtUtc` |  | NO |  |
| `IX_AuditLogs_WorkspaceId_CreatedAtUtc` | `WorkspaceId`, `CreatedAtUtc` |  | NO |  |

**Append-only:** `TR_AuditLogs_AppendOnly` rejects UPDATE and DELETE with error 51000.

### JobRecords

Supporting table. Durable background-job leases, retry counts and dead-letter state.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `WorkspaceId` | int | YES |  |
| `JobType` | nvarchar(40) | NO |  |
| `JobStatus` | nvarchar(32) | NO |  |
| `Priority` | int | NO |  |
| `DeduplicationKey` | nvarchar(200) | YES |  |
| `PayloadJson` | nvarchar(max) | NO | `(N'{}')` |
| `AttemptCount` | int | NO |  |
| `MaxAttempts` | int | NO |  |
| `LeaseOwner` | nvarchar(200) | YES |  |
| `LeaseExpiresAtUtc` | datetime2(3) | YES |  |
| `ScheduledAtUtc` | datetime2(3) | NO |  |
| `StartedAtUtc` | datetime2(3) | YES |  |
| `CompletedAtUtc` | datetime2(3) | YES |  |
| `LastError` | nvarchar(4000) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_JobRecords` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_JobRecords_Workspaces_WorkspaceId` | `WorkspaceId` | `Workspaces`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_JobRecords_AttemptCount` | `([AttemptCount]>=(0))` |
| `CK_JobRecords_JobStatus` | `([JobStatus]='Running' OR [JobStatus]='Queued' OR [JobStatus]='Leased' OR [JobStatus]='Failed' OR [JobStatus]='DeadLettered' OR [JobStatus]='Completed' OR [JobStatus]='Cancelled')` |
| `CK_JobRecords_JobType` | `([JobType]='VolatilityAnalysis' OR [JobType]='Scoring' OR [JobType]='ReportGeneration' OR [JobType]='RawDumpSweep' OR [JobType]='NotificationDispatch' OR [JobType]='Normalization' OR [JobType]='CasePurge' OR [JobType]='AiCorrelation')` |
| `CK_JobRecords_MaxAttempts` | `([MaxAttempts]>(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_JobRecords_JobStatus_ScheduledAtUtc` | `JobStatus`, `ScheduledAtUtc` |  | NO |  |
| `IX_JobRecords_LeaseExpiresAtUtc` | `LeaseExpiresAtUtc` |  | NO |  |
| `IX_JobRecords_WorkspaceId` | `WorkspaceId` |  | NO |  |
| `UX_JobRecords_DeduplicationKey` | `DeduplicationKey` |  | YES | `([DeduplicationKey] IS NOT NULL)` |

## Cases and evidence

### **Cases**

Core domain table. Case metadata, status, priority, reference number, JSON tags and soft delete.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `WorkspaceId` | int | NO |  |
| `CaseNumber` | nvarchar(500) | NO |  |
| `Title` | nvarchar(300) | NO |  |
| `Description` | nvarchar(4000) | YES |  |
| `ReferenceNumber` | nvarchar(64) | YES |  |
| `Tags` | nvarchar(500) | YES |  |
| `CaseStatus` | nvarchar(32) | NO |  |
| `Priority` | nvarchar(20) | NO | `(N'Medium')` |
| `CreatedByUserId` | int | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |
| `ClosedAtUtc` | datetime2(3) | YES |  |
| `IsDeleted` | bit | NO | `(CONVERT([bit],(0)))` |
| `DeletedAtUtc` | datetime2(3) | YES |  |
| `RowVersion` | timestamp | NO |  |

**Primary key:** `PK_Cases` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_Cases_Users_CreatedByUserId` | `CreatedByUserId` | `Users`(`Id`) | NO_ACTION |
| `FK_Cases_Workspaces_WorkspaceId` | `WorkspaceId` | `Workspaces`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_Cases_CaseNumber_NotBlank` | `(len([CaseNumber])>(0))` |
| `CK_Cases_CaseStatus` | `([CaseStatus]='UnderReview' OR [CaseStatus]='Open' OR [CaseStatus]='InProgress' OR [CaseStatus]='Closed' OR [CaseStatus]='Archived')` |
| `CK_Cases_Priority` | `([Priority]='Medium' OR [Priority]='Low' OR [Priority]='High' OR [Priority]='Critical')` |
| `CK_Cases_Tags_Json` | `([Tags] IS NULL OR isjson([Tags])=(1))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_Cases_CreatedByUserId` | `CreatedByUserId` |  | NO |  |
| `IX_Cases_Title` | `Title` |  | NO |  |
| `IX_Cases_UpdatedAtUtc` | `UpdatedAtUtc` |  | NO |  |
| `IX_Cases_WorkspaceId_CaseStatus_UpdatedAtUtc` | `WorkspaceId`, `CaseStatus`, `UpdatedAtUtc` |  | NO |  |
| `UX_Cases_WorkspaceId_CaseNumber` | `WorkspaceId`, `CaseNumber` |  | YES |  |
| `UX_Cases_WorkspaceId_ReferenceNumber` | `WorkspaceId`, `ReferenceNumber` |  | YES | `([ReferenceNumber] IS NOT NULL)` |

### **CaseAssignments**

Core domain table. Investigator assignments; unique per case and investigator.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `CaseId` | int | NO |  |
| `InvestigatorId` | int | NO |  |
| `AssignedByUserId` | int | NO |  |
| `AssignedAtUtc` | datetime2(3) | NO |  |
| `RevokedAtUtc` | datetime2(3) | YES |  |
| `Notes` | nvarchar(1000) | YES |  |

**Primary key:** `PK_CaseAssignments` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_CaseAssignments_Cases_CaseId` | `CaseId` | `Cases`(`Id`) | CASCADE |
| `FK_CaseAssignments_Users_AssignedByUserId` | `AssignedByUserId` | `Users`(`Id`) | NO_ACTION |
| `FK_CaseAssignments_Users_InvestigatorId` | `InvestigatorId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:** none.

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_CaseAssignments_AssignedByUserId` | `AssignedByUserId` |  | NO |  |
| `IX_CaseAssignments_InvestigatorId_CaseId` | `InvestigatorId`, `CaseId` |  | NO |  |
| `UX_CaseAssignments_CaseId_InvestigatorId` | `CaseId`, `InvestigatorId` |  | YES |  |

### **Evidence**

Core domain table. Uploaded memory-image metadata, SHA-256, random storage name and dump-deletion audit.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `CaseId` | int | NO |  |
| `UploadedByUserId` | int | NO |  |
| `FileName` | nvarchar(512) | NO |  |
| `Description` | nvarchar(1000) | YES |  |
| `StorageName` | nvarchar(255) | NO |  |
| `StoragePath` | nvarchar(1000) | NO |  |
| `ContentType` | nvarchar(100) | YES |  |
| `EvidenceType` | nvarchar(32) | NO |  |
| `EvidenceStatus` | nvarchar(32) | NO |  |
| `SizeBytes` | bigint | NO |  |
| `IntegrityHash` | nvarchar(64) | NO |  |
| `HashAlgorithm` | nvarchar(20) | NO | `(N'SHA-256')` |
| `UploadedAtUtc` | datetime2(3) | NO |  |
| `VerifiedAtUtc` | datetime2(3) | YES |  |
| `RawDumpDeletedAtUtc` | datetime2(3) | YES |  |
| `RawDumpDeletionOutcome` | nvarchar(32) | NO |  |
| `RawDumpDeletionMethod` | nvarchar(100) | YES |  |
| `RawDumpDeletionVerification` | nvarchar(500) | YES |  |
| `IsDeleted` | bit | NO | `(CONVERT([bit],(0)))` |
| `DeletedAtUtc` | datetime2(3) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_Evidence` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_Evidence_Cases_CaseId` | `CaseId` | `Cases`(`Id`) | CASCADE |
| `FK_Evidence_Users_UploadedByUserId` | `UploadedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_Evidence_DeletionOutcome` | `([RawDumpDeletionOutcome]='Succeeded' OR [RawDumpDeletionOutcome]='NotSupported' OR [RawDumpDeletionOutcome]='NotRequested' OR [RawDumpDeletionOutcome]='Failed')` |
| `CK_Evidence_EvidenceStatus` | `([EvidenceStatus]='Verified' OR [EvidenceStatus]='Uploading' OR [EvidenceStatus]='Uploaded' OR [EvidenceStatus]='Rejected' OR [EvidenceStatus]='Failed' OR [EvidenceStatus]='Deleted' OR [EvidenceStatus]='Created')` |
| `CK_Evidence_EvidenceType` | `([EvidenceType]='Other' OR [EvidenceType]='MemoryDump')` |
| `CK_Evidence_SizeBytes` | `([SizeBytes]>=(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_Evidence_CaseId` | `CaseId` |  | NO |  |
| `IX_Evidence_FileName` | `FileName` |  | NO |  |
| `IX_Evidence_IntegrityHash` | `IntegrityHash` |  | NO |  |
| `IX_Evidence_UploadedByUserId` | `UploadedByUserId` |  | NO |  |
| `UX_Evidence_StorageName` | `StorageName` |  | YES |  |

### EvidenceCustodyLog

Supporting table. Append-only chain-of-custody events (trigger-protected).

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | bigint IDENTITY | NO |  |
| `EvidenceId` | int | NO |  |
| `CustodyAction` | nvarchar(32) | NO |  |
| `PerformedByUserId` | int | YES |  |
| `EvidenceHash` | nvarchar(64) | YES |  |
| `Details` | nvarchar(1000) | YES |  |
| `IpAddress` | nvarchar(45) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_EvidenceCustodyLog` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_EvidenceCustodyLog_Evidence_EvidenceId` | `EvidenceId` | `Evidence`(`Id`) | NO_ACTION |
| `FK_EvidenceCustodyLog_Users_PerformedByUserId` | `PerformedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_EvidenceCustodyLog_CustodyAction` | `([CustodyAction]='Viewed' OR [CustodyAction]='UploadStarted' OR [CustodyAction]='UploadCompleted' OR [CustodyAction]='RawDumpDeleted' OR [CustodyAction]='HashVerified' OR [CustodyAction]='Exported' OR [CustodyAction]='Downloaded' OR [CustodyAction]='Deleted' OR [CustodyAction]='Created' OR [CustodyAction]='AnalysisStarted' OR [CustodyAction]='AnalysisCompleted')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_EvidenceCustodyLog_EvidenceId_CreatedAtUtc` | `EvidenceId`, `CreatedAtUtc` |  | NO |  |
| `IX_EvidenceCustodyLog_PerformedByUserId` | `PerformedByUserId` |  | NO |  |

**Append-only:** `TR_EvidenceCustodyLog_AppendOnly` rejects UPDATE and DELETE with error 51000.

### UploadSessions

Supporting table. Resumable chunked-upload state and expiry.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `EvidenceId` | int | NO |  |
| `CreatedByUserId` | int | NO |  |
| `UploadSessionStatus` | nvarchar(32) | NO |  |
| `ChunkSizeBytes` | int | NO |  |
| `TotalChunks` | int | NO |  |
| `TotalBytes` | bigint | NO |  |
| `ReceivedBytes` | bigint | NO |  |
| `ReceivedChunksJson` | nvarchar(max) | NO | `(N'[]')` |
| `ExpiresAtUtc` | datetime2(3) | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `LastActivityAtUtc` | datetime2(3) | NO |  |
| `CompletedAtUtc` | datetime2(3) | YES |  |
| `FailureReason` | nvarchar(4000) | YES |  |

**Primary key:** `PK_UploadSessions` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_UploadSessions_Evidence_EvidenceId` | `EvidenceId` | `Evidence`(`Id`) | CASCADE |
| `FK_UploadSessions_Users_CreatedByUserId` | `CreatedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_UploadSessions_ChunkSizeBytes` | `([ChunkSizeBytes]>(0))` |
| `CK_UploadSessions_ReceivedBytes` | `([ReceivedBytes]>=(0))` |
| `CK_UploadSessions_Status` | `([UploadSessionStatus]='Uploading' OR [UploadSessionStatus]='Rejected' OR [UploadSessionStatus]='Paused' OR [UploadSessionStatus]='Expired' OR [UploadSessionStatus]='Created' OR [UploadSessionStatus]='Completed' OR [UploadSessionStatus]='Aborted')` |
| `CK_UploadSessions_TotalChunks` | `([TotalChunks]>=(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_UploadSessions_CreatedByUserId` | `CreatedByUserId` |  | NO |  |
| `IX_UploadSessions_EvidenceId_UploadSessionStatus` | `EvidenceId`, `UploadSessionStatus` |  | NO |  |
| `IX_UploadSessions_ExpiresAtUtc` | `ExpiresAtUtc` |  | NO |  |

## Analysis

### **AnalysisRuns**

Core domain table. One Volatility attempt per evidence item with current stage and deletion outcome.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `EvidenceId` | int | NO |  |
| `InitiatedByUserId` | int | NO |  |
| `AnalysisRunStatus` | nvarchar(32) | NO |  |
| `AttemptNumber` | int | NO |  |
| `VolatilityToolName` | nvarchar(100) | NO |  |
| `VolatilityToolVersion` | nvarchar(50) | NO |  |
| `NormalizedSchemaVersion` | nvarchar(50) | NO |  |
| `CorrelationId` | nvarchar(100) | YES |  |
| `DeterministicScore` | int | YES |  |
| `AiBlendedScore` | int | YES |  |
| `CurrentStage` | nvarchar(50) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `StartedAtUtc` | datetime2(3) | YES |  |
| `CompletedAtUtc` | datetime2(3) | YES |  |
| `FailureReason` | nvarchar(4000) | YES |  |
| `RawDumpDeletionAttemptedAtUtc` | datetime2(3) | YES |  |
| `RawDumpDeletionOutcome` | nvarchar(32) | NO |  |
| `RawDumpDeletionMethod` | nvarchar(100) | YES |  |
| `RawDumpDeletionVerification` | nvarchar(500) | YES |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_AnalysisRuns` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_AnalysisRuns_Evidence_EvidenceId` | `EvidenceId` | `Evidence`(`Id`) | CASCADE |
| `FK_AnalysisRuns_Users_InitiatedByUserId` | `InitiatedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_AnalysisRuns_AiBlendedScore` | `([AiBlendedScore] IS NULL OR [AiBlendedScore]>=(0) AND [AiBlendedScore]<=(100))` |
| `CK_AnalysisRuns_AttemptNumber` | `([AttemptNumber]>(0))` |
| `CK_AnalysisRuns_CurrentStage` | `([CurrentStage] IS NULL OR ([CurrentStage]='VolatilityAnalysis' OR [CurrentStage]='ResultNormalization' OR [CurrentStage]='EvidenceValidation' OR [CurrentStage]='Completion' OR [CurrentStage]='ArtifactExtraction'))` |
| `CK_AnalysisRuns_DeletionOutcome` | `([RawDumpDeletionOutcome]='Succeeded' OR [RawDumpDeletionOutcome]='NotSupported' OR [RawDumpDeletionOutcome]='NotRequested' OR [RawDumpDeletionOutcome]='Failed')` |
| `CK_AnalysisRuns_DeterministicScore` | `([DeterministicScore] IS NULL OR [DeterministicScore]>=(0) AND [DeterministicScore]<=(100))` |
| `CK_AnalysisRuns_Status` | `([AnalysisRunStatus]='Running' OR [AnalysisRunStatus]='Queued' OR [AnalysisRunStatus]='Failed' OR [AnalysisRunStatus]='CompletedWithWarnings' OR [AnalysisRunStatus]='Completed' OR [AnalysisRunStatus]='Cancelled')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_AnalysisRuns_EvidenceId_AnalysisRunStatus` | `EvidenceId`, `AnalysisRunStatus` |  | NO |  |
| `IX_AnalysisRuns_InitiatedByUserId` | `InitiatedByUserId` |  | NO |  |
| `UX_AnalysisRuns_EvidenceId_AttemptNumber` | `EvidenceId`, `AttemptNumber` |  | YES |  |

### PluginRuns

Supporting table. Per-plugin status, exit code, timing, row count and error.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `AnalysisRunId` | int | NO |  |
| `PluginName` | nvarchar(100) | NO |  |
| `PluginVersion` | nvarchar(50) | NO |  |
| `PluginRunStatus` | nvarchar(32) | NO |  |
| `ExitCode` | int | YES |  |
| `DurationMs` | bigint | YES |  |
| `RowCount` | int | YES |  |
| `OutputPath` | nvarchar(1000) | YES |  |
| `ParametersJson` | nvarchar(max) | YES |  |
| `ErrorMessage` | nvarchar(4000) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `StartedAtUtc` | datetime2(3) | YES |  |
| `CompletedAtUtc` | datetime2(3) | YES |  |

**Primary key:** `PK_PluginRuns` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_PluginRuns_AnalysisRuns_AnalysisRunId` | `AnalysisRunId` | `AnalysisRuns`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_PluginRuns_DurationMs` | `([DurationMs] IS NULL OR [DurationMs]>=(0))` |
| `CK_PluginRuns_RowCount` | `([RowCount] IS NULL OR [RowCount]>=(0))` |
| `CK_PluginRuns_Status` | `([PluginRunStatus]='TimedOut' OR [PluginRunStatus]='Skipped' OR [PluginRunStatus]='Running' OR [PluginRunStatus]='Pending' OR [PluginRunStatus]='Failed' OR [PluginRunStatus]='Completed')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `UX_PluginRuns_AnalysisRunId_PluginName` | `AnalysisRunId`, `PluginName` |  | YES |  |

### AnalysisStageEvents

Supporting table. History of the five analysis stages with real timestamps and errors.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `AnalysisRunId` | int | NO |  |
| `Stage` | nvarchar(50) | NO |  |
| `StageStatus` | nvarchar(32) | NO |  |
| `StartedAtUtc` | datetime2(3) | YES |  |
| `CompletedAtUtc` | datetime2(3) | YES |  |
| `ErrorMessage` | nvarchar(4000) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_AnalysisStageEvents` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_AnalysisStageEvents_AnalysisRuns_AnalysisRunId` | `AnalysisRunId` | `AnalysisRuns`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_AnalysisStageEvents_Stage` | `([Stage]='VolatilityAnalysis' OR [Stage]='ResultNormalization' OR [Stage]='EvidenceValidation' OR [Stage]='Completion' OR [Stage]='ArtifactExtraction')` |
| `CK_AnalysisStageEvents_Status` | `([StageStatus]='Skipped' OR [StageStatus]='Running' OR [StageStatus]='Pending' OR [StageStatus]='Failed' OR [StageStatus]='Completed')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `UX_AnalysisStageEvents_AnalysisRunId_Stage` | `AnalysisRunId`, `Stage` |  | YES |  |

### **AnalysisOutputs**

Core domain table. Retained Volatility and normalized output files with hashes.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `AnalysisRunId` | int | NO |  |
| `OutputFormat` | nvarchar(32) | NO |  |
| `SchemaVersion` | nvarchar(50) | NO |  |
| `StoragePath` | nvarchar(1000) | NO |  |
| `Sha256` | nvarchar(64) | NO |  |
| `SizeBytes` | bigint | NO |  |
| `IsRetained` | bit | NO | `(CONVERT([bit],(1)))` |
| `AiResponseReference` | nvarchar(200) | YES |  |
| `GeneratedAtUtc` | datetime2(3) | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_AnalysisOutputs` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_AnalysisOutputs_AnalysisRuns_AnalysisRunId` | `AnalysisRunId` | `AnalysisRuns`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_AnalysisOutputs_OutputFormat` | `([OutputFormat]='VolatilityJson' OR [OutputFormat]='NormalizedV1')` |
| `CK_AnalysisOutputs_SizeBytes` | `([SizeBytes]>=(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_AnalysisOutputs_AnalysisRunId_OutputFormat` | `AnalysisRunId`, `OutputFormat` |  | NO |  |

### NormalizedArtifacts

Supporting table. Normalized process, network and module rows with JSON payloads.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | bigint IDENTITY | NO |  |
| `AnalysisRunId` | int | NO |  |
| `StableId` | nvarchar(100) | NO |  |
| `ArtifactType` | nvarchar(32) | NO |  |
| `Name` | nvarchar(300) | NO |  |
| `OccurredAtUtc` | datetime2(3) | YES |  |
| `DataJson` | nvarchar(max) | NO | `(N'{}')` |
| `IsSuspicious` | bit | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_NormalizedArtifacts` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_NormalizedArtifacts_AnalysisRuns_AnalysisRunId` | `AnalysisRunId` | `AnalysisRuns`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_NormalizedArtifacts_ArtifactType` | `([ArtifactType]='User' OR [ArtifactType]='Service' OR [ArtifactType]='Registry' OR [ArtifactType]='Process' OR [ArtifactType]='Other' OR [ArtifactType]='NetworkConnection' OR [ArtifactType]='Module' OR [ArtifactType]='Handle' OR [ArtifactType]='Driver')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_NormalizedArtifacts_AnalysisRunId_ArtifactType` | `AnalysisRunId`, `ArtifactType` |  | NO |  |
| `UX_NormalizedArtifacts_AnalysisRunId_StableId` | `AnalysisRunId`, `StableId` |  | YES |  |

## Investigation

### **Investigations**

Core domain table. Investigation aggregate; exactly one per case.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `CaseId` | int | NO |  |
| `Title` | nvarchar(300) | NO |  |
| `Summary` | nvarchar(4000) | YES |  |
| `InvestigationStatus` | nvarchar(32) | NO |  |
| `CreatedByUserId` | int | NO |  |
| `StartedAtUtc` | datetime2(3) | NO |  |
| `ClosedAtUtc` | datetime2(3) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |
| `RowVersion` | timestamp | NO |  |

**Primary key:** `PK_Investigations` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_Investigations_Cases_CaseId` | `CaseId` | `Cases`(`Id`) | CASCADE |
| `FK_Investigations_Users_CreatedByUserId` | `CreatedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_Investigations_Status` | `([InvestigationStatus]='UnderReview' OR [InvestigationStatus]='Closed' OR [InvestigationStatus]='Archived' OR [InvestigationStatus]='Active')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_Investigations_CreatedByUserId` | `CreatedByUserId` |  | NO |  |
| `UX_Investigations_CaseId` | `CaseId` |  | YES |  |

### **InvestigationNotes**

Core domain table. Investigator notes attached to an investigation.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `InvestigationId` | int | NO |  |
| `AuthorUserId` | int | NO |  |
| `Content` | nvarchar(max) | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_InvestigationNotes` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_InvestigationNotes_Investigations_InvestigationId` | `InvestigationId` | `Investigations`(`Id`) | CASCADE |
| `FK_InvestigationNotes_Users_AuthorUserId` | `AuthorUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:** none.

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_InvestigationNotes_AuthorUserId` | `AuthorUserId` |  | NO |  |
| `IX_InvestigationNotes_InvestigationId_CreatedAtUtc` | `InvestigationId`, `CreatedAtUtc` |  | NO |  |

### **ForensicFindings**

Core domain table. Findings with severity, deterministic/AI scores and verification state.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `InvestigationId` | int | NO |  |
| `AnalysisRunId` | int | YES |  |
| `Title` | nvarchar(300) | NO |  |
| `Description` | nvarchar(4000) | NO |  |
| `Category` | nvarchar(100) | NO |  |
| `Severity` | nvarchar(32) | NO |  |
| `RiskScore` | int | NO |  |
| `AiConfidence` | int | YES |  |
| `AiScore` | int | YES |  |
| `VerificationStatus` | nvarchar(32) | NO |  |
| `AttackTechniqueId` | nvarchar(20) | YES |  |
| `AttackTactic` | nvarchar(100) | YES |  |
| `ScoreBreakdownJson` | nvarchar(max) | NO | `(N'{}')` |
| `ProvenanceJson` | nvarchar(max) | YES |  |
| `DeduplicationKey` | nvarchar(200) | YES |  |
| `CreatedByUserId` | int | YES |  |
| `VerifiedByUserId` | int | YES |  |
| `VerifiedAtUtc` | datetime2(3) | YES |  |
| `VerificationNote` | nvarchar(2000) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |
| `RowVersion` | timestamp | NO |  |

**Primary key:** `PK_ForensicFindings` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_ForensicFindings_AnalysisRuns_AnalysisRunId` | `AnalysisRunId` | `AnalysisRuns`(`Id`) | NO_ACTION |
| `FK_ForensicFindings_Investigations_InvestigationId` | `InvestigationId` | `Investigations`(`Id`) | CASCADE |
| `FK_ForensicFindings_Users_CreatedByUserId` | `CreatedByUserId` | `Users`(`Id`) | NO_ACTION |
| `FK_ForensicFindings_Users_VerifiedByUserId` | `VerifiedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_ForensicFindings_AiConfidence` | `([AiConfidence] IS NULL OR [AiConfidence]>=(0) AND [AiConfidence]<=(100))` |
| `CK_ForensicFindings_AiScore` | `([AiScore] IS NULL OR [AiScore]>=(0) AND [AiScore]<=(100))` |
| `CK_ForensicFindings_RiskScore` | `([RiskScore]>=(0) AND [RiskScore]<=(100))` |
| `CK_ForensicFindings_Severity` | `([Severity]='Medium' OR [Severity]='Low' OR [Severity]='High' OR [Severity]='Critical')` |
| `CK_ForensicFindings_VerificationStatus` | `([VerificationStatus]='Pending' OR [VerificationStatus]='FalsePositive' OR [VerificationStatus]='Confirmed')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_ForensicFindings_CreatedByUserId` | `CreatedByUserId` |  | NO |  |
| `IX_ForensicFindings_InvestigationId_VerificationStatus_Severity` | `InvestigationId`, `VerificationStatus`, `Severity` |  | NO |  |
| `IX_ForensicFindings_VerifiedByUserId` | `VerifiedByUserId` |  | NO |  |
| `UX_ForensicFindings_AnalysisRunId_DeduplicationKey` | `AnalysisRunId`, `DeduplicationKey` |  | YES | `([AnalysisRunId] IS NOT NULL AND [DeduplicationKey] IS NOT NULL)` |

### **FindingEvidence**

Core domain table. Finding-to-evidence junction with an artifact reference.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `ForensicFindingId` | int | NO |  |
| `EvidenceId` | int | NO |  |
| `ArtifactReference` | nvarchar(200) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_FindingEvidence` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_FindingEvidence_Evidence_EvidenceId` | `EvidenceId` | `Evidence`(`Id`) | NO_ACTION |
| `FK_FindingEvidence_ForensicFindings_ForensicFindingId` | `ForensicFindingId` | `ForensicFindings`(`Id`) | CASCADE |

**Check constraints:** none.

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_FindingEvidence_EvidenceId` | `EvidenceId` |  | NO |  |
| `UX_FindingEvidence_ForensicFindingId_EvidenceId` | `ForensicFindingId`, `EvidenceId` |  | YES |  |

### ScoreVersions

Supporting table. Immutable, explainable score history for runs and findings.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `AnalysisRunId` | int | NO |  |
| `ForensicFindingId` | int | YES |  |
| `Version` | nvarchar(50) | NO |  |
| `DeterministicScore` | int | NO |  |
| `AiConfidence` | int | YES |  |
| `BlendedScore` | int | NO |  |
| `BreakdownJson` | nvarchar(max) | NO | `(N'{}')` |
| `IsCurrent` | bit | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_ScoreVersions` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_ScoreVersions_AnalysisRuns_AnalysisRunId` | `AnalysisRunId` | `AnalysisRuns`(`Id`) | CASCADE |
| `FK_ScoreVersions_ForensicFindings_ForensicFindingId` | `ForensicFindingId` | `ForensicFindings`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_ScoreVersions_AiConfidence` | `([AiConfidence] IS NULL OR [AiConfidence]>=(0) AND [AiConfidence]<=(100))` |
| `CK_ScoreVersions_BlendedScore` | `([BlendedScore]>=(0) AND [BlendedScore]<=(100))` |
| `CK_ScoreVersions_DeterministicScore` | `([DeterministicScore]>=(0) AND [DeterministicScore]<=(100))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_ScoreVersions_AnalysisRunId_IsCurrent` | `AnalysisRunId`, `IsCurrent` |  | NO |  |
| `IX_ScoreVersions_ForensicFindingId` | `ForensicFindingId` |  | NO |  |

### IocItems

Supporting table. Indicators of compromise, unique per investigation, type and value.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `InvestigationId` | int | NO |  |
| `IocType` | nvarchar(32) | NO |  |
| `Value` | nvarchar(500) | NO |  |
| `NormalizedValue` | nvarchar(500) | NO |  |
| `Description` | nvarchar(4000) | YES |  |
| `IsMalicious` | bit | NO |  |
| `EnrichmentJson` | nvarchar(max) | YES |  |
| `CreatedByUserId` | int | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_IocItems` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_IocItems_Investigations_InvestigationId` | `InvestigationId` | `Investigations`(`Id`) | CASCADE |
| `FK_IocItems_Users_CreatedByUserId` | `CreatedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_IocItems_IocType` | `([IocType]='Service' OR [IocType]='RegistryKey' OR [IocType]='Process' OR [IocType]='Other' OR [IocType]='Mutex' OR [IocType]='IpAddress' OR [IocType]='Hash' OR [IocType]='FilePath' OR [IocType]='Domain')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_IocItems_CreatedByUserId` | `CreatedByUserId` |  | NO |  |
| `UX_IocItems_InvestigationId_IocType_NormalizedValue` | `InvestigationId`, `IocType`, `NormalizedValue` |  | YES |  |

### **Timelines**

Core domain table. One timeline per investigation.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `InvestigationId` | int | NO |  |
| `Version` | nvarchar(50) | NO |  |
| `CreatedByUserId` | int | YES |  |
| `GeneratedAtUtc` | datetime2(3) | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_Timelines` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_Timelines_Investigations_InvestigationId` | `InvestigationId` | `Investigations`(`Id`) | CASCADE |
| `FK_Timelines_Users_CreatedByUserId` | `CreatedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:** none.

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_Timelines_CreatedByUserId` | `CreatedByUserId` |  | NO |  |
| `UX_Timelines_InvestigationId` | `InvestigationId` |  | YES |  |

### **TimelineEvents**

Core domain table. Ordered timeline events, optionally linked to a finding.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | bigint IDENTITY | NO |  |
| `TimelineId` | int | NO |  |
| `ForensicFindingId` | int | YES |  |
| `TimelineEventType` | nvarchar(32) | NO |  |
| `OccurredAtUtc` | datetime2(3) | NO |  |
| `Title` | nvarchar(300) | NO |  |
| `Description` | nvarchar(4000) | NO |  |
| `IsSuspicious` | bit | NO |  |
| `AttackTechniqueId` | nvarchar(20) | YES |  |
| `EvidenceReference` | nvarchar(200) | YES |  |
| `SortOrder` | int | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_TimelineEvents` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_TimelineEvents_ForensicFindings_ForensicFindingId` | `ForensicFindingId` | `ForensicFindings`(`Id`) | NO_ACTION |
| `FK_TimelineEvents_Timelines_TimelineId` | `TimelineId` | `Timelines`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_TimelineEvents_EventType` | `([TimelineEventType]='ServiceActivity' OR [TimelineEventType]='RegistryActivity' OR [TimelineEventType]='ProcessStart' OR [TimelineEventType]='Other' OR [TimelineEventType]='NetworkConnection' OR [TimelineEventType]='Logon' OR [TimelineEventType]='Logoff' OR [TimelineEventType]='FileActivity' OR [TimelineEventType]='CommandExecuted' OR [TimelineEventType]='CodeInjection')` |
| `CK_TimelineEvents_SortOrder` | `([SortOrder]>=(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_TimelineEvents_ForensicFindingId` | `ForensicFindingId` |  | NO |  |
| `IX_TimelineEvents_TimelineId_OccurredAtUtc` | `TimelineId`, `OccurredAtUtc` |  | NO |  |

## Reports and AI

### **Reports**

Core domain table. Report aggregate with review state and latest version number.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `InvestigationId` | int | NO |  |
| `ReportType` | nvarchar(32) | NO |  |
| `Title` | nvarchar(300) | NO |  |
| `ReportStatus` | nvarchar(32) | NO |  |
| `GeneratedByUserId` | int | NO |  |
| `GeneratedAtUtc` | datetime2(3) | NO |  |
| `ReviewedByUserId` | int | YES |  |
| `ReviewedAtUtc` | datetime2(3) | YES |  |
| `ReviewNote` | nvarchar(2000) | YES |  |
| `LatestVersionNumber` | int | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |
| `RowVersion` | timestamp | NO |  |

**Primary key:** `PK_Reports` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_Reports_Investigations_InvestigationId` | `InvestigationId` | `Investigations`(`Id`) | CASCADE |
| `FK_Reports_Users_GeneratedByUserId` | `GeneratedByUserId` | `Users`(`Id`) | NO_ACTION |
| `FK_Reports_Users_ReviewedByUserId` | `ReviewedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_Reports_LatestVersionNumber` | `([LatestVersionNumber]>(0))` |
| `CK_Reports_ReportStatus` | `([ReportStatus]='UnderReview' OR [ReportStatus]='Reviewed' OR [ReportStatus]='Generated' OR [ReportStatus]='Failed' OR [ReportStatus]='Draft')` |
| `CK_Reports_ReportType` | `([ReportType]='Technical' OR [ReportType]='Executive')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_Reports_GeneratedByUserId` | `GeneratedByUserId` |  | NO |  |
| `IX_Reports_InvestigationId_ReportType` | `InvestigationId`, `ReportType` |  | NO |  |
| `IX_Reports_ReviewedByUserId` | `ReviewedByUserId` |  | NO |  |

### ReportVersions

Supporting table. Immutable generated report versions with PDF hash and storage path.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `ReportId` | int | NO |  |
| `VersionNumber` | int | NO |  |
| `ReportStatus` | nvarchar(32) | NO |  |
| `StoragePath` | nvarchar(1000) | NO |  |
| `Sha256` | nvarchar(64) | NO |  |
| `SizeBytes` | bigint | NO |  |
| `SnapshotJson` | nvarchar(max) | NO | `(N'{}')` |
| `SchemaVersion` | nvarchar(50) | NO |  |
| `GeneratedByUserId` | int | NO |  |
| `GeneratedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_ReportVersions` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_ReportVersions_Reports_ReportId` | `ReportId` | `Reports`(`Id`) | CASCADE |
| `FK_ReportVersions_Users_GeneratedByUserId` | `GeneratedByUserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_ReportVersions_SizeBytes` | `([SizeBytes]>=(0))` |
| `CK_ReportVersions_Status` | `([ReportStatus]='UnderReview' OR [ReportStatus]='Reviewed' OR [ReportStatus]='Generated' OR [ReportStatus]='Failed' OR [ReportStatus]='Draft')` |
| `CK_ReportVersions_VersionNumber` | `([VersionNumber]>(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_ReportVersions_GeneratedByUserId` | `GeneratedByUserId` |  | NO |  |
| `UX_ReportVersions_ReportId_VersionNumber` | `ReportId`, `VersionNumber` |  | YES |  |

### **ReportFindings**

Core domain table. Findings included in or excluded from a report version.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `ReportVersionId` | int | NO |  |
| `ForensicFindingId` | int | NO |  |
| `IsIncluded` | bit | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_ReportFindings` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_ReportFindings_ForensicFindings_ForensicFindingId` | `ForensicFindingId` | `ForensicFindings`(`Id`) | NO_ACTION |
| `FK_ReportFindings_ReportVersions_ReportVersionId` | `ReportVersionId` | `ReportVersions`(`Id`) | CASCADE |

**Check constraints:** none.

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_ReportFindings_ForensicFindingId` | `ForensicFindingId` |  | NO |  |
| `UX_ReportFindings_ReportVersionId_ForensicFindingId` | `ReportVersionId`, `ForensicFindingId` |  | YES |  |

### AiConversations

Supporting table. AI chat conversations scoped to a case and investigation.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `CaseId` | int | NO |  |
| `InvestigationId` | int | YES |  |
| `UserId` | int | NO |  |
| `Title` | nvarchar(300) | NO |  |
| `AiConversationStatus` | nvarchar(32) | NO |  |
| `Provider` | nvarchar(100) | NO |  |
| `Model` | nvarchar(100) | NO |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_AiConversations` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_AiConversations_Cases_CaseId` | `CaseId` | `Cases`(`Id`) | CASCADE |
| `FK_AiConversations_Investigations_InvestigationId` | `InvestigationId` | `Investigations`(`Id`) | NO_ACTION |
| `FK_AiConversations_Users_UserId` | `UserId` | `Users`(`Id`) | NO_ACTION |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_AiConversations_Status` | `([AiConversationStatus]='Archived' OR [AiConversationStatus]='Active')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_AiConversations_CaseId_UserId` | `CaseId`, `UserId` |  | NO |  |
| `IX_AiConversations_InvestigationId` | `InvestigationId` |  | NO |  |
| `IX_AiConversations_UserId` | `UserId` |  | NO |  |

### AiMessages

Supporting table. Ordered AI messages with content hashes and evidence references.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `AiConversationId` | int | NO |  |
| `AiMessageRole` | nvarchar(32) | NO |  |
| `SequenceNumber` | int | NO |  |
| `Content` | nvarchar(max) | NO |  |
| `ContentHash` | nvarchar(64) | NO |  |
| `EvidenceReferencesJson` | nvarchar(max) | YES |  |
| `ProviderRequestId` | nvarchar(200) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |

**Primary key:** `PK_AiMessages` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_AiMessages_AiConversations_AiConversationId` | `AiConversationId` | `AiConversations`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_AiMessages_Role` | `([AiMessageRole]='User' OR [AiMessageRole]='System' OR [AiMessageRole]='Assistant')` |
| `CK_AiMessages_SequenceNumber` | `([SequenceNumber]>=(0))` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `UX_AiMessages_AiConversationId_SequenceNumber` | `AiConversationId`, `SequenceNumber` |  | YES |  |

### AiOutboxRequests

Supporting table. Durable exactly-once AI submission outbox with idempotency key.

| Column | SQL Server type | Null | Default |
|---|---|---|---|
| `Id` | int IDENTITY | NO |  |
| `AnalysisRunId` | int | NO |  |
| `IdempotencyKey` | nvarchar(128) | NO |  |
| `AiOutboxStatus` | nvarchar(32) | NO |  |
| `AttemptCount` | int | NO |  |
| `ContractVersion` | nvarchar(50) | NO |  |
| `RequestHash` | nvarchar(64) | NO |  |
| `RequestJson` | nvarchar(max) | NO | `(N'{}')` |
| `ResponseJson` | nvarchar(max) | YES |  |
| `ResponseHash` | nvarchar(64) | YES |  |
| `LeaseOwner` | nvarchar(200) | YES |  |
| `LeaseExpiresAtUtc` | datetime2(3) | YES |  |
| `NextAttemptAtUtc` | datetime2(3) | YES |  |
| `LastError` | nvarchar(4000) | YES |  |
| `CreatedAtUtc` | datetime2(3) | NO |  |
| `UpdatedAtUtc` | datetime2(3) | NO |  |
| `CompletedAtUtc` | datetime2(3) | YES |  |

**Primary key:** `PK_AiOutboxRequests` (`Id`)

**Foreign keys:**

| Constraint | Column(s) | References | Delete |
|---|---|---|---|
| `FK_AiOutboxRequests_AnalysisRuns_AnalysisRunId` | `AnalysisRunId` | `AnalysisRuns`(`Id`) | CASCADE |

**Check constraints:**

| Constraint | Definition |
|---|---|
| `CK_AiOutboxRequests_AttemptCount` | `([AttemptCount]>=(0))` |
| `CK_AiOutboxRequests_Status` | `([AiOutboxStatus]='Pending' OR [AiOutboxStatus]='InFlight' OR [AiOutboxStatus]='Failed' OR [AiOutboxStatus]='DeadLettered' OR [AiOutboxStatus]='Completed')` |

**Indexes:**

| Index | Key column(s) | Included | Unique | Filter |
|---|---|---|---|---|
| `IX_AiOutboxRequests_AiOutboxStatus_NextAttemptAtUtc` | `AiOutboxStatus`, `NextAttemptAtUtc` |  | NO |  |
| `UX_AiOutboxRequests_AnalysisRunId` | `AnalysisRunId` |  | YES |  |
| `UX_AiOutboxRequests_IdempotencyKey` | `IdempotencyKey` |  | YES |  |

## Foreign key count

The 33 tables declare **61 foreign keys**. All `AnalysisRuns`/`Cases`/`Investigations`/`ForensicFindings`/`Reports`-owned relationships use the
delete behaviour shown above; user references use NO ACTION so user history is never cascade-deleted.
