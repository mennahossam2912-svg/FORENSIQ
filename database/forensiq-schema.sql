IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Users] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [Email] nvarchar(320) NOT NULL,
        [PasswordHash] nvarchar(512) NOT NULL,
        [IsEmailVerified] bit NOT NULL,
        [EmailVerifiedAtUtc] datetime2(3) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [AccessFailedCount] int NOT NULL DEFAULT 0,
        [LockoutEndUtc] datetime2(3) NULL,
        [LastLoginAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Users_AccessFailedCount] CHECK ([AccessFailedCount] >= 0),
        CONSTRAINT [CK_Users_Email_NotBlank] CHECK (LEN([Email]) > 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[RefreshTokens] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [FamilyId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [ReplacedByTokenHash] nvarchar(128) NULL,
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        [CreatedByIp] nvarchar(45) NULL,
        [RevokedByIp] nvarchar(45) NULL,
        [UserAgent] nvarchar(512) NULL,
        [IsReuseDetected] bit NOT NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RefreshTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[UserTokens] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Purpose] nvarchar(32) NOT NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [ConsumedAtUtc] datetime2(3) NULL,
        [CreatedByIp] nvarchar(45) NULL,
        [ConsumedByIp] nvarchar(45) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_UserTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_UserTokens_Purpose] CHECK ([Purpose] IN ('EmailVerification', 'PasswordReset')),
        CONSTRAINT [FK_UserTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Workspaces] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [WorkspaceType] nvarchar(32) NOT NULL,
        [OwnerId] int NOT NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeletedAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_Workspaces] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Workspaces_WorkspaceType] CHECK ([WorkspaceType] IN ('Personal', 'Team')),
        CONSTRAINT [FK_Workspaces_Users_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [WorkspaceId] int NULL,
        [UserId] int NULL,
        [AuditAction] nvarchar(40) NOT NULL,
        [EntityType] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NULL,
        [CorrelationId] nvarchar(100) NULL,
        [IpAddress] nvarchar(45) NULL,
        [UserAgent] nvarchar(512) NULL,
        [DetailsJson] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AuditLogs_AuditAction] CHECK ([AuditAction] IN ('AccessDenied', 'AiCorrelationSubmitted', 'AiQuestionAsked', 'AnalysisCompleted', 'AnalysisFailed', 'AnalysisStarted', 'CaseAssigned', 'CaseClosed', 'CaseCreated', 'CaseDeleted', 'CaseUpdated', 'EvidenceDeleted', 'EvidenceDownloaded', 'EvidenceUploaded', 'EvidenceVerified', 'FindingReopened', 'FindingVerified', 'InvitationAccepted', 'InvitationSent', 'ReportExported', 'ReportGenerated', 'ReportReviewed', 'TokenRefreshed', 'UserEmailVerified', 'UserLoggedIn', 'UserLoggedOut', 'UserPasswordReset', 'UserRegistered', 'WorkspaceCreated', 'WorkspaceMemberAdded', 'WorkspaceMemberRemoved')),
        CONSTRAINT [FK_AuditLogs_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AuditLogs_Workspaces_WorkspaceId] FOREIGN KEY ([WorkspaceId]) REFERENCES [dbo].[Workspaces] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Cases] (
        [Id] int NOT NULL IDENTITY,
        [WorkspaceId] int NOT NULL,
        [CaseNumber] nvarchar(500) NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Description] nvarchar(4000) NULL,
        [ReferenceNumber] nvarchar(64) NULL,
        [Tags] nvarchar(500) NULL,
        [CaseStatus] nvarchar(32) NOT NULL,
        [Priority] nvarchar(20) NOT NULL DEFAULT N'Medium',
        [CreatedByUserId] int NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        [ClosedAtUtc] datetime2(3) NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeletedAtUtc] datetime2(3) NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Cases] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Cases_CaseNumber_NotBlank] CHECK (LEN([CaseNumber]) > 0),
        CONSTRAINT [CK_Cases_CaseStatus] CHECK ([CaseStatus] IN ('Archived', 'Closed', 'InProgress', 'Open', 'UnderReview')),
        CONSTRAINT [CK_Cases_Priority] CHECK ([Priority] IN ('Critical', 'High', 'Low', 'Medium')),
        CONSTRAINT [CK_Cases_Tags_Json] CHECK ([Tags] IS NULL OR ISJSON([Tags]) = 1),
        CONSTRAINT [FK_Cases_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Cases_Workspaces_WorkspaceId] FOREIGN KEY ([WorkspaceId]) REFERENCES [dbo].[Workspaces] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[JobRecords] (
        [Id] int NOT NULL IDENTITY,
        [WorkspaceId] int NULL,
        [JobType] nvarchar(40) NOT NULL,
        [JobStatus] nvarchar(32) NOT NULL,
        [Priority] int NOT NULL,
        [DeduplicationKey] nvarchar(200) NULL,
        [PayloadJson] nvarchar(max) NOT NULL DEFAULT N'{}',
        [AttemptCount] int NOT NULL,
        [MaxAttempts] int NOT NULL,
        [LeaseOwner] nvarchar(200) NULL,
        [LeaseExpiresAtUtc] datetime2(3) NULL,
        [ScheduledAtUtc] datetime2(3) NOT NULL,
        [StartedAtUtc] datetime2(3) NULL,
        [CompletedAtUtc] datetime2(3) NULL,
        [LastError] nvarchar(4000) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_JobRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_JobRecords_AttemptCount] CHECK ([AttemptCount] >= 0),
        CONSTRAINT [CK_JobRecords_JobStatus] CHECK ([JobStatus] IN ('Cancelled', 'Completed', 'DeadLettered', 'Failed', 'Leased', 'Queued', 'Running')),
        CONSTRAINT [CK_JobRecords_JobType] CHECK ([JobType] IN ('AiCorrelation', 'CasePurge', 'Normalization', 'NotificationDispatch', 'RawDumpSweep', 'ReportGeneration', 'Scoring', 'VolatilityAnalysis')),
        CONSTRAINT [CK_JobRecords_MaxAttempts] CHECK ([MaxAttempts] > 0),
        CONSTRAINT [FK_JobRecords_Workspaces_WorkspaceId] FOREIGN KEY ([WorkspaceId]) REFERENCES [dbo].[Workspaces] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Notifications] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [WorkspaceId] int NULL,
        [Type] nvarchar(40) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(2000) NOT NULL,
        [TargetType] nvarchar(50) NULL,
        [TargetId] nvarchar(100) NULL,
        [IsRead] bit NOT NULL DEFAULT CAST(0 AS bit),
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [ReadAtUtc] datetime2(3) NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Notifications_Type] CHECK ([Type] IN ('AnalysisCompleted', 'AnalysisCompletedWithWarnings', 'AnalysisFailed', 'InvitationReceived', 'ReportReviewRequested', 'System', 'WorkspaceEvent')),
        CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Notifications_Workspaces_WorkspaceId] FOREIGN KEY ([WorkspaceId]) REFERENCES [dbo].[Workspaces] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[WorkspaceInvitations] (
        [Id] int NOT NULL IDENTITY,
        [WorkspaceId] int NOT NULL,
        [Email] nvarchar(320) NOT NULL,
        [Role] nvarchar(32) NOT NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [InvitedByUserId] int NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [AcceptedAtUtc] datetime2(3) NULL,
        [AcceptedByUserId] int NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        CONSTRAINT [PK_WorkspaceInvitations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_WorkspaceInvitations_Role] CHECK ([Role] IN ('Investigator', 'Supervisor')),
        CONSTRAINT [FK_WorkspaceInvitations_Users_AcceptedByUserId] FOREIGN KEY ([AcceptedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WorkspaceInvitations_Users_InvitedByUserId] FOREIGN KEY ([InvitedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WorkspaceInvitations_Workspaces_WorkspaceId] FOREIGN KEY ([WorkspaceId]) REFERENCES [dbo].[Workspaces] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[WorkspaceMembers] (
        [Id] int NOT NULL IDENTITY,
        [WorkspaceId] int NOT NULL,
        [UserId] int NOT NULL,
        [Role] nvarchar(32) NOT NULL,
        [InvitedByUserId] int NULL,
        [JoinedAtUtc] datetime2(3) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_WorkspaceMembers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_WorkspaceMembers_Role] CHECK ([Role] IN ('Investigator', 'Supervisor')),
        CONSTRAINT [FK_WorkspaceMembers_Users_InvitedByUserId] FOREIGN KEY ([InvitedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WorkspaceMembers_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WorkspaceMembers_Workspaces_WorkspaceId] FOREIGN KEY ([WorkspaceId]) REFERENCES [dbo].[Workspaces] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[CaseAssignments] (
        [Id] int NOT NULL IDENTITY,
        [CaseId] int NOT NULL,
        [InvestigatorId] int NOT NULL,
        [AssignedByUserId] int NOT NULL,
        [AssignedAtUtc] datetime2(3) NOT NULL,
        [RevokedAtUtc] datetime2(3) NULL,
        [Notes] nvarchar(1000) NULL,
        CONSTRAINT [PK_CaseAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CaseAssignments_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [dbo].[Cases] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CaseAssignments_Users_AssignedByUserId] FOREIGN KEY ([AssignedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CaseAssignments_Users_InvestigatorId] FOREIGN KEY ([InvestigatorId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Evidence] (
        [Id] int NOT NULL IDENTITY,
        [CaseId] int NOT NULL,
        [UploadedByUserId] int NOT NULL,
        [FileName] nvarchar(512) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [StorageName] nvarchar(255) NOT NULL,
        [StoragePath] nvarchar(1000) NOT NULL,
        [ContentType] nvarchar(100) NULL,
        [EvidenceType] nvarchar(32) NOT NULL,
        [EvidenceStatus] nvarchar(32) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [IntegrityHash] nvarchar(64) NOT NULL,
        [HashAlgorithm] nvarchar(20) NOT NULL DEFAULT N'SHA-256',
        [UploadedAtUtc] datetime2(3) NOT NULL,
        [VerifiedAtUtc] datetime2(3) NULL,
        [RawDumpDeletedAtUtc] datetime2(3) NULL,
        [RawDumpDeletionOutcome] nvarchar(32) NOT NULL,
        [RawDumpDeletionMethod] nvarchar(100) NULL,
        [RawDumpDeletionVerification] nvarchar(500) NULL,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [DeletedAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_Evidence] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Evidence_DeletionOutcome] CHECK ([RawDumpDeletionOutcome] IN ('Failed', 'NotRequested', 'NotSupported', 'Succeeded')),
        CONSTRAINT [CK_Evidence_EvidenceStatus] CHECK ([EvidenceStatus] IN ('Created', 'Deleted', 'Failed', 'Rejected', 'Uploaded', 'Uploading', 'Verified')),
        CONSTRAINT [CK_Evidence_EvidenceType] CHECK ([EvidenceType] IN ('MemoryDump', 'Other')),
        CONSTRAINT [CK_Evidence_SizeBytes] CHECK ([SizeBytes] >= 0),
        CONSTRAINT [FK_Evidence_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [dbo].[Cases] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Evidence_Users_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Investigations] (
        [Id] int NOT NULL IDENTITY,
        [CaseId] int NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Summary] nvarchar(4000) NULL,
        [InvestigationStatus] nvarchar(32) NOT NULL,
        [CreatedByUserId] int NOT NULL,
        [StartedAtUtc] datetime2(3) NOT NULL,
        [ClosedAtUtc] datetime2(3) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Investigations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Investigations_Status] CHECK ([InvestigationStatus] IN ('Active', 'Archived', 'Closed', 'UnderReview')),
        CONSTRAINT [FK_Investigations_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [dbo].[Cases] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Investigations_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[AnalysisRuns] (
        [Id] int NOT NULL IDENTITY,
        [EvidenceId] int NOT NULL,
        [InitiatedByUserId] int NOT NULL,
        [AnalysisRunStatus] nvarchar(32) NOT NULL,
        [AttemptNumber] int NOT NULL,
        [VolatilityToolName] nvarchar(100) NOT NULL,
        [VolatilityToolVersion] nvarchar(50) NOT NULL,
        [NormalizedSchemaVersion] nvarchar(50) NOT NULL,
        [CorrelationId] nvarchar(100) NULL,
        [DeterministicScore] int NULL,
        [AiBlendedScore] int NULL,
        [CurrentStage] nvarchar(50) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [StartedAtUtc] datetime2(3) NULL,
        [CompletedAtUtc] datetime2(3) NULL,
        [FailureReason] nvarchar(4000) NULL,
        [RawDumpDeletionAttemptedAtUtc] datetime2(3) NULL,
        [RawDumpDeletionOutcome] nvarchar(32) NOT NULL,
        [RawDumpDeletionMethod] nvarchar(100) NULL,
        [RawDumpDeletionVerification] nvarchar(500) NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_AnalysisRuns] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AnalysisRuns_AiBlendedScore] CHECK ([AiBlendedScore] IS NULL OR [AiBlendedScore] BETWEEN 0 AND 100),
        CONSTRAINT [CK_AnalysisRuns_AttemptNumber] CHECK ([AttemptNumber] > 0),
        CONSTRAINT [CK_AnalysisRuns_CurrentStage] CHECK ([CurrentStage] IS NULL OR [CurrentStage] IN ('ArtifactExtraction', 'Completion', 'EvidenceValidation', 'ResultNormalization', 'VolatilityAnalysis')),
        CONSTRAINT [CK_AnalysisRuns_DeletionOutcome] CHECK ([RawDumpDeletionOutcome] IN ('Failed', 'NotRequested', 'NotSupported', 'Succeeded')),
        CONSTRAINT [CK_AnalysisRuns_DeterministicScore] CHECK ([DeterministicScore] IS NULL OR [DeterministicScore] BETWEEN 0 AND 100),
        CONSTRAINT [CK_AnalysisRuns_Status] CHECK ([AnalysisRunStatus] IN ('Cancelled', 'Completed', 'CompletedWithWarnings', 'Failed', 'Queued', 'Running')),
        CONSTRAINT [FK_AnalysisRuns_Evidence_EvidenceId] FOREIGN KEY ([EvidenceId]) REFERENCES [dbo].[Evidence] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AnalysisRuns_Users_InitiatedByUserId] FOREIGN KEY ([InitiatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[EvidenceCustodyLog] (
        [Id] bigint NOT NULL IDENTITY,
        [EvidenceId] int NOT NULL,
        [CustodyAction] nvarchar(32) NOT NULL,
        [PerformedByUserId] int NULL,
        [EvidenceHash] nvarchar(64) NULL,
        [Details] nvarchar(1000) NULL,
        [IpAddress] nvarchar(45) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_EvidenceCustodyLog] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EvidenceCustodyLog_CustodyAction] CHECK ([CustodyAction] IN ('AnalysisCompleted', 'AnalysisStarted', 'Created', 'Deleted', 'Downloaded', 'Exported', 'HashVerified', 'RawDumpDeleted', 'UploadCompleted', 'UploadStarted', 'Viewed')),
        CONSTRAINT [FK_EvidenceCustodyLog_Evidence_EvidenceId] FOREIGN KEY ([EvidenceId]) REFERENCES [dbo].[Evidence] ([Id]),
        CONSTRAINT [FK_EvidenceCustodyLog_Users_PerformedByUserId] FOREIGN KEY ([PerformedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[UploadSessions] (
        [Id] int NOT NULL IDENTITY,
        [EvidenceId] int NOT NULL,
        [CreatedByUserId] int NOT NULL,
        [UploadSessionStatus] nvarchar(32) NOT NULL,
        [ChunkSizeBytes] int NOT NULL,
        [TotalChunks] int NOT NULL,
        [TotalBytes] bigint NOT NULL,
        [ReceivedBytes] bigint NOT NULL,
        [ReceivedChunksJson] nvarchar(max) NOT NULL DEFAULT N'[]',
        [ExpiresAtUtc] datetime2(3) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [LastActivityAtUtc] datetime2(3) NOT NULL,
        [CompletedAtUtc] datetime2(3) NULL,
        [FailureReason] nvarchar(4000) NULL,
        CONSTRAINT [PK_UploadSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_UploadSessions_ChunkSizeBytes] CHECK ([ChunkSizeBytes] > 0),
        CONSTRAINT [CK_UploadSessions_ReceivedBytes] CHECK ([ReceivedBytes] >= 0),
        CONSTRAINT [CK_UploadSessions_Status] CHECK ([UploadSessionStatus] IN ('Aborted', 'Completed', 'Created', 'Expired', 'Paused', 'Rejected', 'Uploading')),
        CONSTRAINT [CK_UploadSessions_TotalChunks] CHECK ([TotalChunks] >= 0),
        CONSTRAINT [FK_UploadSessions_Evidence_EvidenceId] FOREIGN KEY ([EvidenceId]) REFERENCES [dbo].[Evidence] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UploadSessions_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[AiConversations] (
        [Id] int NOT NULL IDENTITY,
        [CaseId] int NOT NULL,
        [InvestigationId] int NULL,
        [UserId] int NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [AiConversationStatus] nvarchar(32) NOT NULL,
        [Provider] nvarchar(100) NOT NULL,
        [Model] nvarchar(100) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_AiConversations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AiConversations_Status] CHECK ([AiConversationStatus] IN ('Active', 'Archived')),
        CONSTRAINT [FK_AiConversations_Cases_CaseId] FOREIGN KEY ([CaseId]) REFERENCES [dbo].[Cases] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AiConversations_Investigations_InvestigationId] FOREIGN KEY ([InvestigationId]) REFERENCES [dbo].[Investigations] ([Id]),
        CONSTRAINT [FK_AiConversations_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[InvestigationNotes] (
        [Id] int NOT NULL IDENTITY,
        [InvestigationId] int NOT NULL,
        [AuthorUserId] int NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_InvestigationNotes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvestigationNotes_Investigations_InvestigationId] FOREIGN KEY ([InvestigationId]) REFERENCES [dbo].[Investigations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_InvestigationNotes_Users_AuthorUserId] FOREIGN KEY ([AuthorUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[IocItems] (
        [Id] int NOT NULL IDENTITY,
        [InvestigationId] int NOT NULL,
        [IocType] nvarchar(32) NOT NULL,
        [Value] nvarchar(500) NOT NULL,
        [NormalizedValue] nvarchar(500) NOT NULL,
        [Description] nvarchar(4000) NULL,
        [IsMalicious] bit NOT NULL,
        [EnrichmentJson] nvarchar(max) NULL,
        [CreatedByUserId] int NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_IocItems] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_IocItems_IocType] CHECK ([IocType] IN ('Domain', 'FilePath', 'Hash', 'IpAddress', 'Mutex', 'Other', 'Process', 'RegistryKey', 'Service')),
        CONSTRAINT [FK_IocItems_Investigations_InvestigationId] FOREIGN KEY ([InvestigationId]) REFERENCES [dbo].[Investigations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_IocItems_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Reports] (
        [Id] int NOT NULL IDENTITY,
        [InvestigationId] int NOT NULL,
        [ReportType] nvarchar(32) NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [ReportStatus] nvarchar(32) NOT NULL,
        [GeneratedByUserId] int NOT NULL,
        [GeneratedAtUtc] datetime2(3) NOT NULL,
        [ReviewedByUserId] int NULL,
        [ReviewedAtUtc] datetime2(3) NULL,
        [ReviewNote] nvarchar(2000) NULL,
        [LatestVersionNumber] int NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Reports] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Reports_LatestVersionNumber] CHECK ([LatestVersionNumber] > 0),
        CONSTRAINT [CK_Reports_ReportStatus] CHECK ([ReportStatus] IN ('Draft', 'Failed', 'Generated', 'Reviewed', 'UnderReview')),
        CONSTRAINT [CK_Reports_ReportType] CHECK ([ReportType] IN ('Executive', 'Technical')),
        CONSTRAINT [FK_Reports_Investigations_InvestigationId] FOREIGN KEY ([InvestigationId]) REFERENCES [dbo].[Investigations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Reports_Users_GeneratedByUserId] FOREIGN KEY ([GeneratedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reports_Users_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[Timelines] (
        [Id] int NOT NULL IDENTITY,
        [InvestigationId] int NOT NULL,
        [Version] nvarchar(50) NOT NULL,
        [CreatedByUserId] int NULL,
        [GeneratedAtUtc] datetime2(3) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_Timelines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Timelines_Investigations_InvestigationId] FOREIGN KEY ([InvestigationId]) REFERENCES [dbo].[Investigations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Timelines_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[AiOutboxRequests] (
        [Id] int NOT NULL IDENTITY,
        [AnalysisRunId] int NOT NULL,
        [IdempotencyKey] nvarchar(128) NOT NULL,
        [AiOutboxStatus] nvarchar(32) NOT NULL,
        [AttemptCount] int NOT NULL,
        [ContractVersion] nvarchar(50) NOT NULL,
        [RequestHash] nvarchar(64) NOT NULL,
        [RequestJson] nvarchar(max) NOT NULL DEFAULT N'{}',
        [ResponseJson] nvarchar(max) NULL,
        [ResponseHash] nvarchar(64) NULL,
        [LeaseOwner] nvarchar(200) NULL,
        [LeaseExpiresAtUtc] datetime2(3) NULL,
        [NextAttemptAtUtc] datetime2(3) NULL,
        [LastError] nvarchar(4000) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        [CompletedAtUtc] datetime2(3) NULL,
        CONSTRAINT [PK_AiOutboxRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AiOutboxRequests_AttemptCount] CHECK ([AttemptCount] >= 0),
        CONSTRAINT [CK_AiOutboxRequests_Status] CHECK ([AiOutboxStatus] IN ('Completed', 'DeadLettered', 'Failed', 'InFlight', 'Pending')),
        CONSTRAINT [FK_AiOutboxRequests_AnalysisRuns_AnalysisRunId] FOREIGN KEY ([AnalysisRunId]) REFERENCES [dbo].[AnalysisRuns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[AnalysisOutputs] (
        [Id] int NOT NULL IDENTITY,
        [AnalysisRunId] int NOT NULL,
        [OutputFormat] nvarchar(32) NOT NULL,
        [SchemaVersion] nvarchar(50) NOT NULL,
        [StoragePath] nvarchar(1000) NOT NULL,
        [Sha256] nvarchar(64) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [IsRetained] bit NOT NULL DEFAULT CAST(1 AS bit),
        [AiResponseReference] nvarchar(200) NULL,
        [GeneratedAtUtc] datetime2(3) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_AnalysisOutputs] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AnalysisOutputs_OutputFormat] CHECK ([OutputFormat] IN ('NormalizedV1', 'VolatilityJson')),
        CONSTRAINT [CK_AnalysisOutputs_SizeBytes] CHECK ([SizeBytes] >= 0),
        CONSTRAINT [FK_AnalysisOutputs_AnalysisRuns_AnalysisRunId] FOREIGN KEY ([AnalysisRunId]) REFERENCES [dbo].[AnalysisRuns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[AnalysisStageEvents] (
        [Id] int NOT NULL IDENTITY,
        [AnalysisRunId] int NOT NULL,
        [Stage] nvarchar(50) NOT NULL,
        [StageStatus] nvarchar(32) NOT NULL,
        [StartedAtUtc] datetime2(3) NULL,
        [CompletedAtUtc] datetime2(3) NULL,
        [ErrorMessage] nvarchar(4000) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_AnalysisStageEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AnalysisStageEvents_Stage] CHECK ([Stage] IN ('ArtifactExtraction', 'Completion', 'EvidenceValidation', 'ResultNormalization', 'VolatilityAnalysis')),
        CONSTRAINT [CK_AnalysisStageEvents_Status] CHECK ([StageStatus] IN ('Completed', 'Failed', 'Pending', 'Running', 'Skipped')),
        CONSTRAINT [FK_AnalysisStageEvents_AnalysisRuns_AnalysisRunId] FOREIGN KEY ([AnalysisRunId]) REFERENCES [dbo].[AnalysisRuns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[ForensicFindings] (
        [Id] int NOT NULL IDENTITY,
        [InvestigationId] int NOT NULL,
        [AnalysisRunId] int NULL,
        [Title] nvarchar(300) NOT NULL,
        [Description] nvarchar(4000) NOT NULL,
        [Category] nvarchar(100) NOT NULL,
        [Severity] nvarchar(32) NOT NULL,
        [RiskScore] int NOT NULL,
        [AiConfidence] int NULL,
        [AiScore] int NULL,
        [VerificationStatus] nvarchar(32) NOT NULL,
        [AttackTechniqueId] nvarchar(20) NULL,
        [AttackTactic] nvarchar(100) NULL,
        [ScoreBreakdownJson] nvarchar(max) NOT NULL DEFAULT N'{}',
        [ProvenanceJson] nvarchar(max) NULL,
        [DeduplicationKey] nvarchar(200) NULL,
        [CreatedByUserId] int NULL,
        [VerifiedByUserId] int NULL,
        [VerifiedAtUtc] datetime2(3) NULL,
        [VerificationNote] nvarchar(2000) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ForensicFindings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ForensicFindings_AiConfidence] CHECK ([AiConfidence] IS NULL OR [AiConfidence] BETWEEN 0 AND 100),
        CONSTRAINT [CK_ForensicFindings_AiScore] CHECK ([AiScore] IS NULL OR [AiScore] BETWEEN 0 AND 100),
        CONSTRAINT [CK_ForensicFindings_RiskScore] CHECK ([RiskScore] BETWEEN 0 AND 100),
        CONSTRAINT [CK_ForensicFindings_Severity] CHECK ([Severity] IN ('Critical', 'High', 'Low', 'Medium')),
        CONSTRAINT [CK_ForensicFindings_VerificationStatus] CHECK ([VerificationStatus] IN ('Confirmed', 'FalsePositive', 'Pending')),
        CONSTRAINT [FK_ForensicFindings_AnalysisRuns_AnalysisRunId] FOREIGN KEY ([AnalysisRunId]) REFERENCES [dbo].[AnalysisRuns] ([Id]),
        CONSTRAINT [FK_ForensicFindings_Investigations_InvestigationId] FOREIGN KEY ([InvestigationId]) REFERENCES [dbo].[Investigations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ForensicFindings_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ForensicFindings_Users_VerifiedByUserId] FOREIGN KEY ([VerifiedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[NormalizedArtifacts] (
        [Id] bigint NOT NULL IDENTITY,
        [AnalysisRunId] int NOT NULL,
        [StableId] nvarchar(100) NOT NULL,
        [ArtifactType] nvarchar(32) NOT NULL,
        [Name] nvarchar(300) NOT NULL,
        [OccurredAtUtc] datetime2(3) NULL,
        [DataJson] nvarchar(max) NOT NULL DEFAULT N'{}',
        [IsSuspicious] bit NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_NormalizedArtifacts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_NormalizedArtifacts_ArtifactType] CHECK ([ArtifactType] IN ('Driver', 'Handle', 'Module', 'NetworkConnection', 'Other', 'Process', 'Registry', 'Service', 'User')),
        CONSTRAINT [FK_NormalizedArtifacts_AnalysisRuns_AnalysisRunId] FOREIGN KEY ([AnalysisRunId]) REFERENCES [dbo].[AnalysisRuns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[PluginRuns] (
        [Id] int NOT NULL IDENTITY,
        [AnalysisRunId] int NOT NULL,
        [PluginName] nvarchar(100) NOT NULL,
        [PluginVersion] nvarchar(50) NOT NULL,
        [PluginRunStatus] nvarchar(32) NOT NULL,
        [ExitCode] int NULL,
        [DurationMs] bigint NULL,
        [RowCount] int NULL,
        [OutputPath] nvarchar(1000) NULL,
        [ParametersJson] nvarchar(max) NULL,
        [ErrorMessage] nvarchar(4000) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [StartedAtUtc] datetime2(3) NULL,
        [CompletedAtUtc] datetime2(3) NULL,
        CONSTRAINT [PK_PluginRuns] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PluginRuns_DurationMs] CHECK ([DurationMs] IS NULL OR [DurationMs] >= 0),
        CONSTRAINT [CK_PluginRuns_RowCount] CHECK ([RowCount] IS NULL OR [RowCount] >= 0),
        CONSTRAINT [CK_PluginRuns_Status] CHECK ([PluginRunStatus] IN ('Completed', 'Failed', 'Pending', 'Running', 'Skipped', 'TimedOut')),
        CONSTRAINT [FK_PluginRuns_AnalysisRuns_AnalysisRunId] FOREIGN KEY ([AnalysisRunId]) REFERENCES [dbo].[AnalysisRuns] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[AiMessages] (
        [Id] int NOT NULL IDENTITY,
        [AiConversationId] int NOT NULL,
        [AiMessageRole] nvarchar(32) NOT NULL,
        [SequenceNumber] int NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [ContentHash] nvarchar(64) NOT NULL,
        [EvidenceReferencesJson] nvarchar(max) NULL,
        [ProviderRequestId] nvarchar(200) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_AiMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AiMessages_Role] CHECK ([AiMessageRole] IN ('Assistant', 'System', 'User')),
        CONSTRAINT [CK_AiMessages_SequenceNumber] CHECK ([SequenceNumber] >= 0),
        CONSTRAINT [FK_AiMessages_AiConversations_AiConversationId] FOREIGN KEY ([AiConversationId]) REFERENCES [dbo].[AiConversations] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[ReportVersions] (
        [Id] int NOT NULL IDENTITY,
        [ReportId] int NOT NULL,
        [VersionNumber] int NOT NULL,
        [ReportStatus] nvarchar(32) NOT NULL,
        [StoragePath] nvarchar(1000) NOT NULL,
        [Sha256] nvarchar(64) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [SnapshotJson] nvarchar(max) NOT NULL DEFAULT N'{}',
        [SchemaVersion] nvarchar(50) NOT NULL,
        [GeneratedByUserId] int NOT NULL,
        [GeneratedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_ReportVersions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ReportVersions_SizeBytes] CHECK ([SizeBytes] >= 0),
        CONSTRAINT [CK_ReportVersions_Status] CHECK ([ReportStatus] IN ('Draft', 'Failed', 'Generated', 'Reviewed', 'UnderReview')),
        CONSTRAINT [CK_ReportVersions_VersionNumber] CHECK ([VersionNumber] > 0),
        CONSTRAINT [FK_ReportVersions_Reports_ReportId] FOREIGN KEY ([ReportId]) REFERENCES [dbo].[Reports] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ReportVersions_Users_GeneratedByUserId] FOREIGN KEY ([GeneratedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[FindingEvidence] (
        [Id] int NOT NULL IDENTITY,
        [ForensicFindingId] int NOT NULL,
        [EvidenceId] int NOT NULL,
        [ArtifactReference] nvarchar(200) NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_FindingEvidence] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_FindingEvidence_Evidence_EvidenceId] FOREIGN KEY ([EvidenceId]) REFERENCES [dbo].[Evidence] ([Id]),
        CONSTRAINT [FK_FindingEvidence_ForensicFindings_ForensicFindingId] FOREIGN KEY ([ForensicFindingId]) REFERENCES [dbo].[ForensicFindings] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[ScoreVersions] (
        [Id] int NOT NULL IDENTITY,
        [AnalysisRunId] int NOT NULL,
        [ForensicFindingId] int NULL,
        [Version] nvarchar(50) NOT NULL,
        [DeterministicScore] int NOT NULL,
        [AiConfidence] int NULL,
        [BlendedScore] int NOT NULL,
        [BreakdownJson] nvarchar(max) NOT NULL DEFAULT N'{}',
        [IsCurrent] bit NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_ScoreVersions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ScoreVersions_AiConfidence] CHECK ([AiConfidence] IS NULL OR [AiConfidence] BETWEEN 0 AND 100),
        CONSTRAINT [CK_ScoreVersions_BlendedScore] CHECK ([BlendedScore] BETWEEN 0 AND 100),
        CONSTRAINT [CK_ScoreVersions_DeterministicScore] CHECK ([DeterministicScore] BETWEEN 0 AND 100),
        CONSTRAINT [FK_ScoreVersions_AnalysisRuns_AnalysisRunId] FOREIGN KEY ([AnalysisRunId]) REFERENCES [dbo].[AnalysisRuns] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ScoreVersions_ForensicFindings_ForensicFindingId] FOREIGN KEY ([ForensicFindingId]) REFERENCES [dbo].[ForensicFindings] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[TimelineEvents] (
        [Id] bigint NOT NULL IDENTITY,
        [TimelineId] int NOT NULL,
        [ForensicFindingId] int NULL,
        [TimelineEventType] nvarchar(32) NOT NULL,
        [OccurredAtUtc] datetime2(3) NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Description] nvarchar(4000) NOT NULL,
        [IsSuspicious] bit NOT NULL,
        [AttackTechniqueId] nvarchar(20) NULL,
        [EvidenceReference] nvarchar(200) NULL,
        [SortOrder] int NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_TimelineEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TimelineEvents_EventType] CHECK ([TimelineEventType] IN ('CodeInjection', 'CommandExecuted', 'FileActivity', 'Logoff', 'Logon', 'NetworkConnection', 'Other', 'ProcessStart', 'RegistryActivity', 'ServiceActivity')),
        CONSTRAINT [CK_TimelineEvents_SortOrder] CHECK ([SortOrder] >= 0),
        CONSTRAINT [FK_TimelineEvents_ForensicFindings_ForensicFindingId] FOREIGN KEY ([ForensicFindingId]) REFERENCES [dbo].[ForensicFindings] ([Id]),
        CONSTRAINT [FK_TimelineEvents_Timelines_TimelineId] FOREIGN KEY ([TimelineId]) REFERENCES [dbo].[Timelines] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE TABLE [dbo].[ReportFindings] (
        [Id] int NOT NULL IDENTITY,
        [ReportVersionId] int NOT NULL,
        [ForensicFindingId] int NOT NULL,
        [IsIncluded] bit NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        CONSTRAINT [PK_ReportFindings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReportFindings_ForensicFindings_ForensicFindingId] FOREIGN KEY ([ForensicFindingId]) REFERENCES [dbo].[ForensicFindings] ([Id]),
        CONSTRAINT [FK_ReportFindings_ReportVersions_ReportVersionId] FOREIGN KEY ([ReportVersionId]) REFERENCES [dbo].[ReportVersions] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiConversations_CaseId_UserId] ON [dbo].[AiConversations] ([CaseId], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiConversations_InvestigationId] ON [dbo].[AiConversations] ([InvestigationId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiConversations_UserId] ON [dbo].[AiConversations] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AiMessages_AiConversationId_SequenceNumber] ON [dbo].[AiMessages] ([AiConversationId], [SequenceNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AiOutboxRequests_AiOutboxStatus_NextAttemptAtUtc] ON [dbo].[AiOutboxRequests] ([AiOutboxStatus], [NextAttemptAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AiOutboxRequests_AnalysisRunId] ON [dbo].[AiOutboxRequests] ([AnalysisRunId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AiOutboxRequests_IdempotencyKey] ON [dbo].[AiOutboxRequests] ([IdempotencyKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AnalysisOutputs_AnalysisRunId_OutputFormat] ON [dbo].[AnalysisOutputs] ([AnalysisRunId], [OutputFormat]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AnalysisRuns_EvidenceId_AnalysisRunStatus] ON [dbo].[AnalysisRuns] ([EvidenceId], [AnalysisRunStatus]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AnalysisRuns_InitiatedByUserId] ON [dbo].[AnalysisRuns] ([InitiatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AnalysisRuns_EvidenceId_AttemptNumber] ON [dbo].[AnalysisRuns] ([EvidenceId], [AttemptNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AnalysisStageEvents_AnalysisRunId_Stage] ON [dbo].[AnalysisStageEvents] ([AnalysisRunId], [Stage]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_UserId_CreatedAtUtc] ON [dbo].[AuditLogs] ([UserId], [CreatedAtUtc] DESC);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_WorkspaceId_CreatedAtUtc] ON [dbo].[AuditLogs] ([WorkspaceId], [CreatedAtUtc] DESC);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CaseAssignments_AssignedByUserId] ON [dbo].[CaseAssignments] ([AssignedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CaseAssignments_InvestigatorId_CaseId] ON [dbo].[CaseAssignments] ([InvestigatorId], [CaseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CaseAssignments_CaseId_InvestigatorId] ON [dbo].[CaseAssignments] ([CaseId], [InvestigatorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Cases_CreatedByUserId] ON [dbo].[Cases] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Cases_Title] ON [dbo].[Cases] ([Title]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Cases_UpdatedAtUtc] ON [dbo].[Cases] ([UpdatedAtUtc] DESC);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Cases_WorkspaceId_CaseStatus_UpdatedAtUtc] ON [dbo].[Cases] ([WorkspaceId], [CaseStatus], [UpdatedAtUtc] DESC);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Cases_WorkspaceId_CaseNumber] ON [dbo].[Cases] ([WorkspaceId], [CaseNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Cases_WorkspaceId_ReferenceNumber] ON [dbo].[Cases] ([WorkspaceId], [ReferenceNumber]) WHERE [ReferenceNumber] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Evidence_CaseId] ON [dbo].[Evidence] ([CaseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Evidence_FileName] ON [dbo].[Evidence] ([FileName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Evidence_IntegrityHash] ON [dbo].[Evidence] ([IntegrityHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Evidence_UploadedByUserId] ON [dbo].[Evidence] ([UploadedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Evidence_StorageName] ON [dbo].[Evidence] ([StorageName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_EvidenceCustodyLog_EvidenceId_CreatedAtUtc] ON [dbo].[EvidenceCustodyLog] ([EvidenceId], [CreatedAtUtc] DESC);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_EvidenceCustodyLog_PerformedByUserId] ON [dbo].[EvidenceCustodyLog] ([PerformedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_FindingEvidence_EvidenceId] ON [dbo].[FindingEvidence] ([EvidenceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_FindingEvidence_ForensicFindingId_EvidenceId] ON [dbo].[FindingEvidence] ([ForensicFindingId], [EvidenceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ForensicFindings_CreatedByUserId] ON [dbo].[ForensicFindings] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ForensicFindings_InvestigationId_VerificationStatus_Severity] ON [dbo].[ForensicFindings] ([InvestigationId], [VerificationStatus], [Severity]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ForensicFindings_VerifiedByUserId] ON [dbo].[ForensicFindings] ([VerifiedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ForensicFindings_AnalysisRunId_DeduplicationKey] ON [dbo].[ForensicFindings] ([AnalysisRunId], [DeduplicationKey]) WHERE [AnalysisRunId] IS NOT NULL AND [DeduplicationKey] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_InvestigationNotes_AuthorUserId] ON [dbo].[InvestigationNotes] ([AuthorUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_InvestigationNotes_InvestigationId_CreatedAtUtc] ON [dbo].[InvestigationNotes] ([InvestigationId], [CreatedAtUtc] DESC);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Investigations_CreatedByUserId] ON [dbo].[Investigations] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Investigations_CaseId] ON [dbo].[Investigations] ([CaseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IocItems_CreatedByUserId] ON [dbo].[IocItems] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_IocItems_InvestigationId_IocType_NormalizedValue] ON [dbo].[IocItems] ([InvestigationId], [IocType], [NormalizedValue]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobRecords_JobStatus_ScheduledAtUtc] ON [dbo].[JobRecords] ([JobStatus], [ScheduledAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobRecords_LeaseExpiresAtUtc] ON [dbo].[JobRecords] ([LeaseExpiresAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobRecords_WorkspaceId] ON [dbo].[JobRecords] ([WorkspaceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_JobRecords_DeduplicationKey] ON [dbo].[JobRecords] ([DeduplicationKey]) WHERE [DeduplicationKey] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NormalizedArtifacts_AnalysisRunId_ArtifactType] ON [dbo].[NormalizedArtifacts] ([AnalysisRunId], [ArtifactType]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_NormalizedArtifacts_AnalysisRunId_StableId] ON [dbo].[NormalizedArtifacts] ([AnalysisRunId], [StableId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId_IsRead_CreatedAtUtc] ON [dbo].[Notifications] ([UserId], [IsRead], [CreatedAtUtc] DESC);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Notifications_WorkspaceId] ON [dbo].[Notifications] ([WorkspaceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_PluginRuns_AnalysisRunId_PluginName] ON [dbo].[PluginRuns] ([AnalysisRunId], [PluginName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_UserId_FamilyId] ON [dbo].[RefreshTokens] ([UserId], [FamilyId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_RefreshTokens_TokenHash] ON [dbo].[RefreshTokens] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ReportFindings_ForensicFindingId] ON [dbo].[ReportFindings] ([ForensicFindingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ReportFindings_ReportVersionId_ForensicFindingId] ON [dbo].[ReportFindings] ([ReportVersionId], [ForensicFindingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reports_GeneratedByUserId] ON [dbo].[Reports] ([GeneratedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reports_InvestigationId_ReportType] ON [dbo].[Reports] ([InvestigationId], [ReportType]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reports_ReviewedByUserId] ON [dbo].[Reports] ([ReviewedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ReportVersions_GeneratedByUserId] ON [dbo].[ReportVersions] ([GeneratedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_ReportVersions_ReportId_VersionNumber] ON [dbo].[ReportVersions] ([ReportId], [VersionNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ScoreVersions_AnalysisRunId_IsCurrent] ON [dbo].[ScoreVersions] ([AnalysisRunId], [IsCurrent]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ScoreVersions_ForensicFindingId] ON [dbo].[ScoreVersions] ([ForensicFindingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TimelineEvents_ForensicFindingId] ON [dbo].[TimelineEvents] ([ForensicFindingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TimelineEvents_TimelineId_OccurredAtUtc] ON [dbo].[TimelineEvents] ([TimelineId], [OccurredAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Timelines_CreatedByUserId] ON [dbo].[Timelines] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Timelines_InvestigationId] ON [dbo].[Timelines] ([InvestigationId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UploadSessions_CreatedByUserId] ON [dbo].[UploadSessions] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UploadSessions_EvidenceId_UploadSessionStatus] ON [dbo].[UploadSessions] ([EvidenceId], [UploadSessionStatus]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UploadSessions_ExpiresAtUtc] ON [dbo].[UploadSessions] ([ExpiresAtUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Users_Email] ON [dbo].[Users] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UserTokens_UserId_Purpose] ON [dbo].[UserTokens] ([UserId], [Purpose]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_UserTokens_TokenHash] ON [dbo].[UserTokens] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_WorkspaceInvitations_AcceptedByUserId] ON [dbo].[WorkspaceInvitations] ([AcceptedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_WorkspaceInvitations_InvitedByUserId] ON [dbo].[WorkspaceInvitations] ([InvitedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_WorkspaceInvitations_WorkspaceId_Email] ON [dbo].[WorkspaceInvitations] ([WorkspaceId], [Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_WorkspaceInvitations_TokenHash] ON [dbo].[WorkspaceInvitations] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_WorkspaceMembers_InvitedByUserId] ON [dbo].[WorkspaceMembers] ([InvitedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_WorkspaceMembers_UserId] ON [dbo].[WorkspaceMembers] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_WorkspaceMembers_WorkspaceId_UserId] ON [dbo].[WorkspaceMembers] ([WorkspaceId], [UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Workspaces_OwnerId] ON [dbo].[Workspaces] ([OwnerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_AuditLogs_AppendOnly]
    ON [dbo].[AuditLogs]
    AFTER UPDATE, DELETE
    AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51000, ''AuditLogs is append-only: UPDATE and DELETE are not permitted.'', 1;
    END;');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_EvidenceCustodyLog_AppendOnly]
    ON [dbo].[EvidenceCustodyLog]
    AFTER UPDATE, DELETE
    AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51000, ''EvidenceCustodyLog is append-only: UPDATE and DELETE are not permitted.'', 1;
    END;');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212005504_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261212005504_InitialCreate', N'8.0.34');
END;
GO

COMMIT;
GO

