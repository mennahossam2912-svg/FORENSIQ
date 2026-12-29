namespace ForensIQ.Core.Enums;

/// <summary>Ownership model of a workspace. Personal workspaces always contain one member.</summary>
public enum WorkspaceType
{
    Personal,
    Team,
}

/// <summary>Role a user holds inside one workspace. Roles are never global.</summary>
public enum WorkspaceRole
{
    Supervisor,
    Investigator,
}

/// <summary>Lifecycle of a case. The UI renders <see cref="Closed"/> as "Completed".</summary>
public enum CaseStatus
{
    Open,
    InProgress,
    UnderReview,
    Closed,
    Archived,
}

/// <summary>Analyst-assigned priority of a case.</summary>
public enum CasePriority
{
    Low,
    Medium,
    High,
    Critical,
}

/// <summary>Kind of evidence. Only memory images are analysed by the prototype pipeline.</summary>
public enum EvidenceType
{
    MemoryDump,
    Other,
}

/// <summary>Lifecycle of a single evidence record.</summary>
public enum EvidenceStatus
{
    Created,
    Uploading,
    Uploaded,
    Verified,
    Rejected,
    Deleted,
    Failed,
}

/// <summary>Outcome of a raw-dump deletion attempt. Never claims secure overwrite.</summary>
public enum DeletionOutcome
{
    NotRequested,
    Succeeded,
    Failed,
    NotSupported,
}

/// <summary>Lifecycle of a resumable chunked upload session.</summary>
public enum UploadSessionStatus
{
    Created,
    Uploading,
    Paused,
    Completed,
    Expired,
    Rejected,
    Aborted,
}

/// <summary>Lifecycle of one Volatility processing attempt for one evidence item.</summary>
public enum AnalysisRunStatus
{
    Queued,
    Running,
    Completed,
    CompletedWithWarnings,
    Failed,
    Cancelled,
}

/// <summary>The five analysis stages shown by the Analysis Status screen, in execution order.</summary>
public enum AnalysisStage
{
    EvidenceValidation,
    VolatilityAnalysis,
    ArtifactExtraction,
    ResultNormalization,
    Completion,
}

/// <summary>Status of one stage event in an analysis run's stage history.</summary>
public enum AnalysisStageStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Skipped,
}

/// <summary>Lifecycle of one plugin execution inside an analysis run.</summary>
public enum PluginRunStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Skipped,
    TimedOut,
}

/// <summary>Storage format of a retained analysis output.</summary>
public enum AnalysisOutputFormat
{
    VolatilityJson,
    NormalizedV1,
}

/// <summary>Artifact categories produced by the normalizer.</summary>
public enum NormalizedArtifactType
{
    Process,
    NetworkConnection,
    Module,
    Registry,
    Service,
    Driver,
    Handle,
    User,
    Other,
}

/// <summary>Lifecycle of the investigation attached to a case.</summary>
public enum InvestigationStatus
{
    Active,
    UnderReview,
    Closed,
    Archived,
}

/// <summary>Severity assigned to a finding.</summary>
public enum FindingSeverity
{
    Low,
    Medium,
    High,
    Critical,
}

/// <summary>Human review state of a finding. AI never sets this value.</summary>
public enum VerificationStatus
{
    Pending,
    Confirmed,
    FalsePositive,
}

/// <summary>Type of an indicator of compromise.</summary>
public enum IocType
{
    Process,
    FilePath,
    Hash,
    IpAddress,
    Domain,
    RegistryKey,
    Mutex,
    Service,
    Other,
}

/// <summary>Category of a reconstructed timeline event.</summary>
public enum TimelineEventType
{
    Logon,
    ProcessStart,
    CommandExecuted,
    NetworkConnection,
    CodeInjection,
    FileActivity,
    RegistryActivity,
    ServiceActivity,
    Logoff,
    Other,
}

/// <summary>Audience of a generated report.</summary>
public enum ReportType
{
    Technical,
    Executive,
}

/// <summary>Lifecycle of a report and of each immutable report version.</summary>
public enum ReportStatus
{
    Draft,
    Generated,
    UnderReview,
    Reviewed,
    Failed,
}

/// <summary>Lifecycle of an AI conversation.</summary>
public enum AiConversationStatus
{
    Active,
    Archived,
}

/// <summary>Author role of an AI conversation message.</summary>
public enum AiMessageRole
{
    System,
    User,
    Assistant,
}

/// <summary>Delivery state of the durable AI correlation outbox record.</summary>
public enum AiOutboxStatus
{
    Pending,
    InFlight,
    Completed,
    Failed,
    DeadLettered,
}

/// <summary>Kind of durable background job.</summary>
public enum JobType
{
    VolatilityAnalysis,
    Normalization,
    AiCorrelation,
    Scoring,
    ReportGeneration,
    RawDumpSweep,
    CasePurge,
    NotificationDispatch,
}

/// <summary>Lifecycle of a durable background job.</summary>
public enum JobStatus
{
    Queued,
    Leased,
    Running,
    Completed,
    Failed,
    Cancelled,
    DeadLettered,
}

/// <summary>Category of an in-app notification.</summary>
public enum NotificationType
{
    AnalysisCompleted,
    AnalysisCompletedWithWarnings,
    AnalysisFailed,
    ReportReviewRequested,
    InvitationReceived,
    WorkspaceEvent,
    System,
}

/// <summary>Purpose of a single-use, hashed user token.</summary>
public enum UserTokenPurpose
{
    EmailVerification,
    PasswordReset,
}

/// <summary>Evidence chain-of-custody action. Custody rows are append-only.</summary>
public enum CustodyAction
{
    Created,
    UploadStarted,
    UploadCompleted,
    HashVerified,
    Viewed,
    Downloaded,
    AnalysisStarted,
    AnalysisCompleted,
    RawDumpDeleted,
    Exported,
    Deleted,
}

/// <summary>Security-relevant action recorded in the append-only audit log.</summary>
public enum AuditAction
{
    UserRegistered,
    UserLoggedIn,
    UserLoggedOut,
    TokenRefreshed,
    UserEmailVerified,
    UserPasswordReset,
    WorkspaceCreated,
    WorkspaceMemberAdded,
    WorkspaceMemberRemoved,
    InvitationSent,
    InvitationAccepted,
    CaseCreated,
    CaseUpdated,
    CaseAssigned,
    CaseClosed,
    CaseDeleted,
    EvidenceUploaded,
    EvidenceVerified,
    EvidenceDownloaded,
    EvidenceDeleted,
    AnalysisStarted,
    AnalysisCompleted,
    AnalysisFailed,
    FindingVerified,
    FindingReopened,
    ReportGenerated,
    ReportReviewed,
    ReportExported,
    AiQuestionAsked,
    AiCorrelationSubmitted,
    AccessDenied,
}
