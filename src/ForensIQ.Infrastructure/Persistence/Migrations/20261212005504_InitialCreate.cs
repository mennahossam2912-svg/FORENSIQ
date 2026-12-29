using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForensIQ.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dbo");

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    IsEmailVerified = table.Column<bool>(type: "bit", nullable: false),
                    EmailVerifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LockoutEndUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LastLoginAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.CheckConstraint("CK_Users_AccessFailedCount", "[AccessFailedCount] >= 0");
                    table.CheckConstraint("CK_Users_Email_NotBlank", "LEN([Email]) > 0");
                });

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ReplacedByTokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedByIp = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    RevokedByIp = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    IsReuseDetected = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserTokens",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ConsumedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedByIp = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    ConsumedByIp = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserTokens", x => x.Id);
                    table.CheckConstraint("CK_UserTokens_Purpose", "[Purpose] IN ('EmailVerification', 'PasswordReset')");
                    table.ForeignKey(
                        name: "FK_UserTokens_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Workspaces",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    WorkspaceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OwnerId = table.Column<int>(type: "int", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Workspaces", x => x.Id);
                    table.CheckConstraint("CK_Workspaces_WorkspaceType", "[WorkspaceType] IN ('Personal', 'Team')");
                    table.ForeignKey(
                        name: "FK_Workspaces_Users_OwnerId",
                        column: x => x.OwnerId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    AuditAction = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    DetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.CheckConstraint("CK_AuditLogs_AuditAction", "[AuditAction] IN ('AccessDenied', 'AiCorrelationSubmitted', 'AiQuestionAsked', 'AnalysisCompleted', 'AnalysisFailed', 'AnalysisStarted', 'CaseAssigned', 'CaseClosed', 'CaseCreated', 'CaseDeleted', 'CaseUpdated', 'EvidenceDeleted', 'EvidenceDownloaded', 'EvidenceUploaded', 'EvidenceVerified', 'FindingReopened', 'FindingVerified', 'InvitationAccepted', 'InvitationSent', 'ReportExported', 'ReportGenerated', 'ReportReviewed', 'TokenRefreshed', 'UserEmailVerified', 'UserLoggedIn', 'UserLoggedOut', 'UserPasswordReset', 'UserRegistered', 'WorkspaceCreated', 'WorkspaceMemberAdded', 'WorkspaceMemberRemoved')");
                    table.ForeignKey(
                        name: "FK_AuditLogs_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "dbo",
                        principalTable: "Workspaces",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Cases",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    CaseNumber = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Tags = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CaseStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Medium"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cases", x => x.Id);
                    table.CheckConstraint("CK_Cases_CaseNumber_NotBlank", "LEN([CaseNumber]) > 0");
                    table.CheckConstraint("CK_Cases_CaseStatus", "[CaseStatus] IN ('Archived', 'Closed', 'InProgress', 'Open', 'UnderReview')");
                    table.CheckConstraint("CK_Cases_Priority", "[Priority] IN ('Critical', 'High', 'Low', 'Medium')");
                    table.CheckConstraint("CK_Cases_Tags_Json", "[Tags] IS NULL OR ISJSON([Tags]) = 1");
                    table.ForeignKey(
                        name: "FK_Cases_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Cases_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "dbo",
                        principalTable: "Workspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "JobRecords",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: true),
                    JobType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    JobStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    DeduplicationKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    LeaseOwner = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LeaseExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ScheduledAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRecords", x => x.Id);
                    table.CheckConstraint("CK_JobRecords_AttemptCount", "[AttemptCount] >= 0");
                    table.CheckConstraint("CK_JobRecords_JobStatus", "[JobStatus] IN ('Cancelled', 'Completed', 'DeadLettered', 'Failed', 'Leased', 'Queued', 'Running')");
                    table.CheckConstraint("CK_JobRecords_JobType", "[JobType] IN ('AiCorrelation', 'CasePurge', 'Normalization', 'NotificationDispatch', 'RawDumpSweep', 'ReportGeneration', 'Scoring', 'VolatilityAnalysis')");
                    table.CheckConstraint("CK_JobRecords_MaxAttempts", "[MaxAttempts] > 0");
                    table.ForeignKey(
                        name: "FK_JobRecords_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "dbo",
                        principalTable: "Workspaces",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    WorkspaceId = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TargetType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TargetId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsRead = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.CheckConstraint("CK_Notifications_Type", "[Type] IN ('AnalysisCompleted', 'AnalysisCompletedWithWarnings', 'AnalysisFailed', 'InvitationReceived', 'ReportReviewRequested', 'System', 'WorkspaceEvent')");
                    table.ForeignKey(
                        name: "FK_Notifications_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "dbo",
                        principalTable: "Workspaces",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "WorkspaceInvitations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    InvitedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    AcceptedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    AcceptedByUserId = table.Column<int>(type: "int", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkspaceInvitations", x => x.Id);
                    table.CheckConstraint("CK_WorkspaceInvitations_Role", "[Role] IN ('Investigator', 'Supervisor')");
                    table.ForeignKey(
                        name: "FK_WorkspaceInvitations_Users_AcceptedByUserId",
                        column: x => x.AcceptedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkspaceInvitations_Users_InvitedByUserId",
                        column: x => x.InvitedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkspaceInvitations_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "dbo",
                        principalTable: "Workspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkspaceMembers",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    InvitedByUserId = table.Column<int>(type: "int", nullable: true),
                    JoinedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkspaceMembers", x => x.Id);
                    table.CheckConstraint("CK_WorkspaceMembers_Role", "[Role] IN ('Investigator', 'Supervisor')");
                    table.ForeignKey(
                        name: "FK_WorkspaceMembers_Users_InvitedByUserId",
                        column: x => x.InvitedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkspaceMembers_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkspaceMembers_Workspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalSchema: "dbo",
                        principalTable: "Workspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CaseAssignments",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CaseId = table.Column<int>(type: "int", nullable: false),
                    InvestigatorId = table.Column<int>(type: "int", nullable: false),
                    AssignedByUserId = table.Column<int>(type: "int", nullable: false),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaseAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CaseAssignments_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "dbo",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CaseAssignments_Users_AssignedByUserId",
                        column: x => x.AssignedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CaseAssignments_Users_InvestigatorId",
                        column: x => x.InvestigatorId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Evidence",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CaseId = table.Column<int>(type: "int", nullable: false),
                    UploadedByUserId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    StorageName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EvidenceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EvidenceStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    IntegrityHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    HashAlgorithm = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "SHA-256"),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RawDumpDeletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RawDumpDeletionOutcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RawDumpDeletionMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RawDumpDeletionVerification = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Evidence", x => x.Id);
                    table.CheckConstraint("CK_Evidence_DeletionOutcome", "[RawDumpDeletionOutcome] IN ('Failed', 'NotRequested', 'NotSupported', 'Succeeded')");
                    table.CheckConstraint("CK_Evidence_EvidenceStatus", "[EvidenceStatus] IN ('Created', 'Deleted', 'Failed', 'Rejected', 'Uploaded', 'Uploading', 'Verified')");
                    table.CheckConstraint("CK_Evidence_EvidenceType", "[EvidenceType] IN ('MemoryDump', 'Other')");
                    table.CheckConstraint("CK_Evidence_SizeBytes", "[SizeBytes] >= 0");
                    table.ForeignKey(
                        name: "FK_Evidence_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "dbo",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Evidence_Users_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Investigations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CaseId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    InvestigationStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Investigations", x => x.Id);
                    table.CheckConstraint("CK_Investigations_Status", "[InvestigationStatus] IN ('Active', 'Archived', 'Closed', 'UnderReview')");
                    table.ForeignKey(
                        name: "FK_Investigations_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "dbo",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Investigations_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnalysisRuns",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EvidenceId = table.Column<int>(type: "int", nullable: false),
                    InitiatedByUserId = table.Column<int>(type: "int", nullable: false),
                    AnalysisRunStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    VolatilityToolName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    VolatilityToolVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NormalizedSchemaVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DeterministicScore = table.Column<int>(type: "int", nullable: true),
                    AiBlendedScore = table.Column<int>(type: "int", nullable: true),
                    CurrentStage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RawDumpDeletionAttemptedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RawDumpDeletionOutcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RawDumpDeletionMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RawDumpDeletionVerification = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalysisRuns", x => x.Id);
                    table.CheckConstraint("CK_AnalysisRuns_AiBlendedScore", "[AiBlendedScore] IS NULL OR [AiBlendedScore] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_AnalysisRuns_AttemptNumber", "[AttemptNumber] > 0");
                    table.CheckConstraint("CK_AnalysisRuns_CurrentStage", "[CurrentStage] IS NULL OR [CurrentStage] IN ('ArtifactExtraction', 'Completion', 'EvidenceValidation', 'ResultNormalization', 'VolatilityAnalysis')");
                    table.CheckConstraint("CK_AnalysisRuns_DeletionOutcome", "[RawDumpDeletionOutcome] IN ('Failed', 'NotRequested', 'NotSupported', 'Succeeded')");
                    table.CheckConstraint("CK_AnalysisRuns_DeterministicScore", "[DeterministicScore] IS NULL OR [DeterministicScore] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_AnalysisRuns_Status", "[AnalysisRunStatus] IN ('Cancelled', 'Completed', 'CompletedWithWarnings', 'Failed', 'Queued', 'Running')");
                    table.ForeignKey(
                        name: "FK_AnalysisRuns_Evidence_EvidenceId",
                        column: x => x.EvidenceId,
                        principalSchema: "dbo",
                        principalTable: "Evidence",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AnalysisRuns_Users_InitiatedByUserId",
                        column: x => x.InitiatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvidenceCustodyLog",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EvidenceId = table.Column<int>(type: "int", nullable: false),
                    CustodyAction = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PerformedByUserId = table.Column<int>(type: "int", nullable: true),
                    EvidenceHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenceCustodyLog", x => x.Id);
                    table.CheckConstraint("CK_EvidenceCustodyLog_CustodyAction", "[CustodyAction] IN ('AnalysisCompleted', 'AnalysisStarted', 'Created', 'Deleted', 'Downloaded', 'Exported', 'HashVerified', 'RawDumpDeleted', 'UploadCompleted', 'UploadStarted', 'Viewed')");
                    table.ForeignKey(
                        name: "FK_EvidenceCustodyLog_Evidence_EvidenceId",
                        column: x => x.EvidenceId,
                        principalSchema: "dbo",
                        principalTable: "Evidence",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EvidenceCustodyLog_Users_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UploadSessions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EvidenceId = table.Column<int>(type: "int", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    UploadSessionStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ChunkSizeBytes = table.Column<int>(type: "int", nullable: false),
                    TotalChunks = table.Column<int>(type: "int", nullable: false),
                    TotalBytes = table.Column<long>(type: "bigint", nullable: false),
                    ReceivedBytes = table.Column<long>(type: "bigint", nullable: false),
                    ReceivedChunksJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    LastActivityAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UploadSessions", x => x.Id);
                    table.CheckConstraint("CK_UploadSessions_ChunkSizeBytes", "[ChunkSizeBytes] > 0");
                    table.CheckConstraint("CK_UploadSessions_ReceivedBytes", "[ReceivedBytes] >= 0");
                    table.CheckConstraint("CK_UploadSessions_Status", "[UploadSessionStatus] IN ('Aborted', 'Completed', 'Created', 'Expired', 'Paused', 'Rejected', 'Uploading')");
                    table.CheckConstraint("CK_UploadSessions_TotalChunks", "[TotalChunks] >= 0");
                    table.ForeignKey(
                        name: "FK_UploadSessions_Evidence_EvidenceId",
                        column: x => x.EvidenceId,
                        principalSchema: "dbo",
                        principalTable: "Evidence",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UploadSessions_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiConversations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CaseId = table.Column<int>(type: "int", nullable: false),
                    InvestigationId = table.Column<int>(type: "int", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    AiConversationStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiConversations", x => x.Id);
                    table.CheckConstraint("CK_AiConversations_Status", "[AiConversationStatus] IN ('Active', 'Archived')");
                    table.ForeignKey(
                        name: "FK_AiConversations_Cases_CaseId",
                        column: x => x.CaseId,
                        principalSchema: "dbo",
                        principalTable: "Cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AiConversations_Investigations_InvestigationId",
                        column: x => x.InvestigationId,
                        principalSchema: "dbo",
                        principalTable: "Investigations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_AiConversations_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvestigationNotes",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvestigationId = table.Column<int>(type: "int", nullable: false),
                    AuthorUserId = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvestigationNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvestigationNotes_Investigations_InvestigationId",
                        column: x => x.InvestigationId,
                        principalSchema: "dbo",
                        principalTable: "Investigations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InvestigationNotes_Users_AuthorUserId",
                        column: x => x.AuthorUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IocItems",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvestigationId = table.Column<int>(type: "int", nullable: false),
                    IocType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    NormalizedValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    IsMalicious = table.Column<bool>(type: "bit", nullable: false),
                    EnrichmentJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IocItems", x => x.Id);
                    table.CheckConstraint("CK_IocItems_IocType", "[IocType] IN ('Domain', 'FilePath', 'Hash', 'IpAddress', 'Mutex', 'Other', 'Process', 'RegistryKey', 'Service')");
                    table.ForeignKey(
                        name: "FK_IocItems_Investigations_InvestigationId",
                        column: x => x.InvestigationId,
                        principalSchema: "dbo",
                        principalTable: "Investigations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IocItems_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reports",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvestigationId = table.Column<int>(type: "int", nullable: false),
                    ReportType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ReportStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    GeneratedByUserId = table.Column<int>(type: "int", nullable: false),
                    GeneratedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    LatestVersionNumber = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reports", x => x.Id);
                    table.CheckConstraint("CK_Reports_LatestVersionNumber", "[LatestVersionNumber] > 0");
                    table.CheckConstraint("CK_Reports_ReportStatus", "[ReportStatus] IN ('Draft', 'Failed', 'Generated', 'Reviewed', 'UnderReview')");
                    table.CheckConstraint("CK_Reports_ReportType", "[ReportType] IN ('Executive', 'Technical')");
                    table.ForeignKey(
                        name: "FK_Reports_Investigations_InvestigationId",
                        column: x => x.InvestigationId,
                        principalSchema: "dbo",
                        principalTable: "Investigations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Reports_Users_GeneratedByUserId",
                        column: x => x.GeneratedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reports_Users_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Timelines",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvestigationId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    GeneratedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Timelines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Timelines_Investigations_InvestigationId",
                        column: x => x.InvestigationId,
                        principalSchema: "dbo",
                        principalTable: "Investigations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Timelines_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AiOutboxRequests",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnalysisRunId = table.Column<int>(type: "int", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    AiOutboxStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    ContractVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RequestJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    ResponseJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResponseHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    LeaseOwner = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LeaseExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiOutboxRequests", x => x.Id);
                    table.CheckConstraint("CK_AiOutboxRequests_AttemptCount", "[AttemptCount] >= 0");
                    table.CheckConstraint("CK_AiOutboxRequests_Status", "[AiOutboxStatus] IN ('Completed', 'DeadLettered', 'Failed', 'InFlight', 'Pending')");
                    table.ForeignKey(
                        name: "FK_AiOutboxRequests_AnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalSchema: "dbo",
                        principalTable: "AnalysisRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AnalysisOutputs",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnalysisRunId = table.Column<int>(type: "int", nullable: false),
                    OutputFormat = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SchemaVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    IsRetained = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AiResponseReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    GeneratedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalysisOutputs", x => x.Id);
                    table.CheckConstraint("CK_AnalysisOutputs_OutputFormat", "[OutputFormat] IN ('NormalizedV1', 'VolatilityJson')");
                    table.CheckConstraint("CK_AnalysisOutputs_SizeBytes", "[SizeBytes] >= 0");
                    table.ForeignKey(
                        name: "FK_AnalysisOutputs_AnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalSchema: "dbo",
                        principalTable: "AnalysisRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AnalysisStageEvents",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnalysisRunId = table.Column<int>(type: "int", nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StageStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalysisStageEvents", x => x.Id);
                    table.CheckConstraint("CK_AnalysisStageEvents_Stage", "[Stage] IN ('ArtifactExtraction', 'Completion', 'EvidenceValidation', 'ResultNormalization', 'VolatilityAnalysis')");
                    table.CheckConstraint("CK_AnalysisStageEvents_Status", "[StageStatus] IN ('Completed', 'Failed', 'Pending', 'Running', 'Skipped')");
                    table.ForeignKey(
                        name: "FK_AnalysisStageEvents_AnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalSchema: "dbo",
                        principalTable: "AnalysisRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ForensicFindings",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvestigationId = table.Column<int>(type: "int", nullable: false),
                    AnalysisRunId = table.Column<int>(type: "int", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RiskScore = table.Column<int>(type: "int", nullable: false),
                    AiConfidence = table.Column<int>(type: "int", nullable: true),
                    AiScore = table.Column<int>(type: "int", nullable: true),
                    VerificationStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AttackTechniqueId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AttackTactic = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ScoreBreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    ProvenanceJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DeduplicationKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    VerifiedByUserId = table.Column<int>(type: "int", nullable: true),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    VerificationNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForensicFindings", x => x.Id);
                    table.CheckConstraint("CK_ForensicFindings_AiConfidence", "[AiConfidence] IS NULL OR [AiConfidence] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ForensicFindings_AiScore", "[AiScore] IS NULL OR [AiScore] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ForensicFindings_RiskScore", "[RiskScore] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ForensicFindings_Severity", "[Severity] IN ('Critical', 'High', 'Low', 'Medium')");
                    table.CheckConstraint("CK_ForensicFindings_VerificationStatus", "[VerificationStatus] IN ('Confirmed', 'FalsePositive', 'Pending')");
                    table.ForeignKey(
                        name: "FK_ForensicFindings_AnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalSchema: "dbo",
                        principalTable: "AnalysisRuns",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ForensicFindings_Investigations_InvestigationId",
                        column: x => x.InvestigationId,
                        principalSchema: "dbo",
                        principalTable: "Investigations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ForensicFindings_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForensicFindings_Users_VerifiedByUserId",
                        column: x => x.VerifiedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NormalizedArtifacts",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnalysisRunId = table.Column<int>(type: "int", nullable: false),
                    StableId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ArtifactType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DataJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    IsSuspicious = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NormalizedArtifacts", x => x.Id);
                    table.CheckConstraint("CK_NormalizedArtifacts_ArtifactType", "[ArtifactType] IN ('Driver', 'Handle', 'Module', 'NetworkConnection', 'Other', 'Process', 'Registry', 'Service', 'User')");
                    table.ForeignKey(
                        name: "FK_NormalizedArtifacts_AnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalSchema: "dbo",
                        principalTable: "AnalysisRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginRuns",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnalysisRunId = table.Column<int>(type: "int", nullable: false),
                    PluginName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PluginVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PluginRunStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ExitCode = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: true),
                    RowCount = table.Column<int>(type: "int", nullable: true),
                    OutputPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ParametersJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginRuns", x => x.Id);
                    table.CheckConstraint("CK_PluginRuns_DurationMs", "[DurationMs] IS NULL OR [DurationMs] >= 0");
                    table.CheckConstraint("CK_PluginRuns_RowCount", "[RowCount] IS NULL OR [RowCount] >= 0");
                    table.CheckConstraint("CK_PluginRuns_Status", "[PluginRunStatus] IN ('Completed', 'Failed', 'Pending', 'Running', 'Skipped', 'TimedOut')");
                    table.ForeignKey(
                        name: "FK_PluginRuns_AnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalSchema: "dbo",
                        principalTable: "AnalysisRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AiMessages",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AiConversationId = table.Column<int>(type: "int", nullable: false),
                    AiMessageRole = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SequenceNumber = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EvidenceReferencesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProviderRequestId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiMessages", x => x.Id);
                    table.CheckConstraint("CK_AiMessages_Role", "[AiMessageRole] IN ('Assistant', 'System', 'User')");
                    table.CheckConstraint("CK_AiMessages_SequenceNumber", "[SequenceNumber] >= 0");
                    table.ForeignKey(
                        name: "FK_AiMessages_AiConversations_AiConversationId",
                        column: x => x.AiConversationId,
                        principalSchema: "dbo",
                        principalTable: "AiConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReportVersions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReportId = table.Column<int>(type: "int", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ReportStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    SchemaVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    GeneratedByUserId = table.Column<int>(type: "int", nullable: false),
                    GeneratedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportVersions", x => x.Id);
                    table.CheckConstraint("CK_ReportVersions_SizeBytes", "[SizeBytes] >= 0");
                    table.CheckConstraint("CK_ReportVersions_Status", "[ReportStatus] IN ('Draft', 'Failed', 'Generated', 'Reviewed', 'UnderReview')");
                    table.CheckConstraint("CK_ReportVersions_VersionNumber", "[VersionNumber] > 0");
                    table.ForeignKey(
                        name: "FK_ReportVersions_Reports_ReportId",
                        column: x => x.ReportId,
                        principalSchema: "dbo",
                        principalTable: "Reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReportVersions_Users_GeneratedByUserId",
                        column: x => x.GeneratedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FindingEvidence",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ForensicFindingId = table.Column<int>(type: "int", nullable: false),
                    EvidenceId = table.Column<int>(type: "int", nullable: false),
                    ArtifactReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FindingEvidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FindingEvidence_Evidence_EvidenceId",
                        column: x => x.EvidenceId,
                        principalSchema: "dbo",
                        principalTable: "Evidence",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_FindingEvidence_ForensicFindings_ForensicFindingId",
                        column: x => x.ForensicFindingId,
                        principalSchema: "dbo",
                        principalTable: "ForensicFindings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScoreVersions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnalysisRunId = table.Column<int>(type: "int", nullable: false),
                    ForensicFindingId = table.Column<int>(type: "int", nullable: true),
                    Version = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DeterministicScore = table.Column<int>(type: "int", nullable: false),
                    AiConfidence = table.Column<int>(type: "int", nullable: true),
                    BlendedScore = table.Column<int>(type: "int", nullable: false),
                    BreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    IsCurrent = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoreVersions", x => x.Id);
                    table.CheckConstraint("CK_ScoreVersions_AiConfidence", "[AiConfidence] IS NULL OR [AiConfidence] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ScoreVersions_BlendedScore", "[BlendedScore] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_ScoreVersions_DeterministicScore", "[DeterministicScore] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_ScoreVersions_AnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalSchema: "dbo",
                        principalTable: "AnalysisRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ScoreVersions_ForensicFindings_ForensicFindingId",
                        column: x => x.ForensicFindingId,
                        principalSchema: "dbo",
                        principalTable: "ForensicFindings",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TimelineEvents",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TimelineId = table.Column<int>(type: "int", nullable: false),
                    ForensicFindingId = table.Column<int>(type: "int", nullable: true),
                    TimelineEventType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    IsSuspicious = table.Column<bool>(type: "bit", nullable: false),
                    AttackTechniqueId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    EvidenceReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimelineEvents", x => x.Id);
                    table.CheckConstraint("CK_TimelineEvents_EventType", "[TimelineEventType] IN ('CodeInjection', 'CommandExecuted', 'FileActivity', 'Logoff', 'Logon', 'NetworkConnection', 'Other', 'ProcessStart', 'RegistryActivity', 'ServiceActivity')");
                    table.CheckConstraint("CK_TimelineEvents_SortOrder", "[SortOrder] >= 0");
                    table.ForeignKey(
                        name: "FK_TimelineEvents_ForensicFindings_ForensicFindingId",
                        column: x => x.ForensicFindingId,
                        principalSchema: "dbo",
                        principalTable: "ForensicFindings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TimelineEvents_Timelines_TimelineId",
                        column: x => x.TimelineId,
                        principalSchema: "dbo",
                        principalTable: "Timelines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReportFindings",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReportVersionId = table.Column<int>(type: "int", nullable: false),
                    ForensicFindingId = table.Column<int>(type: "int", nullable: false),
                    IsIncluded = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportFindings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportFindings_ForensicFindings_ForensicFindingId",
                        column: x => x.ForensicFindingId,
                        principalSchema: "dbo",
                        principalTable: "ForensicFindings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ReportFindings_ReportVersions_ReportVersionId",
                        column: x => x.ReportVersionId,
                        principalSchema: "dbo",
                        principalTable: "ReportVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiConversations_CaseId_UserId",
                schema: "dbo",
                table: "AiConversations",
                columns: new[] { "CaseId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_AiConversations_InvestigationId",
                schema: "dbo",
                table: "AiConversations",
                column: "InvestigationId");

            migrationBuilder.CreateIndex(
                name: "IX_AiConversations_UserId",
                schema: "dbo",
                table: "AiConversations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_AiMessages_AiConversationId_SequenceNumber",
                schema: "dbo",
                table: "AiMessages",
                columns: new[] { "AiConversationId", "SequenceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiOutboxRequests_AiOutboxStatus_NextAttemptAtUtc",
                schema: "dbo",
                table: "AiOutboxRequests",
                columns: new[] { "AiOutboxStatus", "NextAttemptAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_AiOutboxRequests_AnalysisRunId",
                schema: "dbo",
                table: "AiOutboxRequests",
                column: "AnalysisRunId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AiOutboxRequests_IdempotencyKey",
                schema: "dbo",
                table: "AiOutboxRequests",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnalysisOutputs_AnalysisRunId_OutputFormat",
                schema: "dbo",
                table: "AnalysisOutputs",
                columns: new[] { "AnalysisRunId", "OutputFormat" });

            migrationBuilder.CreateIndex(
                name: "IX_AnalysisRuns_EvidenceId_AnalysisRunStatus",
                schema: "dbo",
                table: "AnalysisRuns",
                columns: new[] { "EvidenceId", "AnalysisRunStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_AnalysisRuns_InitiatedByUserId",
                schema: "dbo",
                table: "AnalysisRuns",
                column: "InitiatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_AnalysisRuns_EvidenceId_AttemptNumber",
                schema: "dbo",
                table: "AnalysisRuns",
                columns: new[] { "EvidenceId", "AttemptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AnalysisStageEvents_AnalysisRunId_Stage",
                schema: "dbo",
                table: "AnalysisStageEvents",
                columns: new[] { "AnalysisRunId", "Stage" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId_CreatedAtUtc",
                schema: "dbo",
                table: "AuditLogs",
                columns: new[] { "UserId", "CreatedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_WorkspaceId_CreatedAtUtc",
                schema: "dbo",
                table: "AuditLogs",
                columns: new[] { "WorkspaceId", "CreatedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_CaseAssignments_AssignedByUserId",
                schema: "dbo",
                table: "CaseAssignments",
                column: "AssignedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CaseAssignments_InvestigatorId_CaseId",
                schema: "dbo",
                table: "CaseAssignments",
                columns: new[] { "InvestigatorId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "UX_CaseAssignments_CaseId_InvestigatorId",
                schema: "dbo",
                table: "CaseAssignments",
                columns: new[] { "CaseId", "InvestigatorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cases_CreatedByUserId",
                schema: "dbo",
                table: "Cases",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_Title",
                schema: "dbo",
                table: "Cases",
                column: "Title");

            migrationBuilder.CreateIndex(
                name: "IX_Cases_UpdatedAtUtc",
                schema: "dbo",
                table: "Cases",
                column: "UpdatedAtUtc",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Cases_WorkspaceId_CaseStatus_UpdatedAtUtc",
                schema: "dbo",
                table: "Cases",
                columns: new[] { "WorkspaceId", "CaseStatus", "UpdatedAtUtc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "UX_Cases_WorkspaceId_CaseNumber",
                schema: "dbo",
                table: "Cases",
                columns: new[] { "WorkspaceId", "CaseNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Cases_WorkspaceId_ReferenceNumber",
                schema: "dbo",
                table: "Cases",
                columns: new[] { "WorkspaceId", "ReferenceNumber" },
                unique: true,
                filter: "[ReferenceNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Evidence_CaseId",
                schema: "dbo",
                table: "Evidence",
                column: "CaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Evidence_FileName",
                schema: "dbo",
                table: "Evidence",
                column: "FileName");

            migrationBuilder.CreateIndex(
                name: "IX_Evidence_IntegrityHash",
                schema: "dbo",
                table: "Evidence",
                column: "IntegrityHash");

            migrationBuilder.CreateIndex(
                name: "IX_Evidence_UploadedByUserId",
                schema: "dbo",
                table: "Evidence",
                column: "UploadedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Evidence_StorageName",
                schema: "dbo",
                table: "Evidence",
                column: "StorageName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceCustodyLog_EvidenceId_CreatedAtUtc",
                schema: "dbo",
                table: "EvidenceCustodyLog",
                columns: new[] { "EvidenceId", "CreatedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceCustodyLog_PerformedByUserId",
                schema: "dbo",
                table: "EvidenceCustodyLog",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FindingEvidence_EvidenceId",
                schema: "dbo",
                table: "FindingEvidence",
                column: "EvidenceId");

            migrationBuilder.CreateIndex(
                name: "UX_FindingEvidence_ForensicFindingId_EvidenceId",
                schema: "dbo",
                table: "FindingEvidence",
                columns: new[] { "ForensicFindingId", "EvidenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForensicFindings_CreatedByUserId",
                schema: "dbo",
                table: "ForensicFindings",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ForensicFindings_InvestigationId_VerificationStatus_Severity",
                schema: "dbo",
                table: "ForensicFindings",
                columns: new[] { "InvestigationId", "VerificationStatus", "Severity" });

            migrationBuilder.CreateIndex(
                name: "IX_ForensicFindings_VerifiedByUserId",
                schema: "dbo",
                table: "ForensicFindings",
                column: "VerifiedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ForensicFindings_AnalysisRunId_DeduplicationKey",
                schema: "dbo",
                table: "ForensicFindings",
                columns: new[] { "AnalysisRunId", "DeduplicationKey" },
                unique: true,
                filter: "[AnalysisRunId] IS NOT NULL AND [DeduplicationKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvestigationNotes_AuthorUserId",
                schema: "dbo",
                table: "InvestigationNotes",
                column: "AuthorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InvestigationNotes_InvestigationId_CreatedAtUtc",
                schema: "dbo",
                table: "InvestigationNotes",
                columns: new[] { "InvestigationId", "CreatedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Investigations_CreatedByUserId",
                schema: "dbo",
                table: "Investigations",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Investigations_CaseId",
                schema: "dbo",
                table: "Investigations",
                column: "CaseId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IocItems_CreatedByUserId",
                schema: "dbo",
                table: "IocItems",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_IocItems_InvestigationId_IocType_NormalizedValue",
                schema: "dbo",
                table: "IocItems",
                columns: new[] { "InvestigationId", "IocType", "NormalizedValue" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobRecords_JobStatus_ScheduledAtUtc",
                schema: "dbo",
                table: "JobRecords",
                columns: new[] { "JobStatus", "ScheduledAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_JobRecords_LeaseExpiresAtUtc",
                schema: "dbo",
                table: "JobRecords",
                column: "LeaseExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_JobRecords_WorkspaceId",
                schema: "dbo",
                table: "JobRecords",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "UX_JobRecords_DeduplicationKey",
                schema: "dbo",
                table: "JobRecords",
                column: "DeduplicationKey",
                unique: true,
                filter: "[DeduplicationKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NormalizedArtifacts_AnalysisRunId_ArtifactType",
                schema: "dbo",
                table: "NormalizedArtifacts",
                columns: new[] { "AnalysisRunId", "ArtifactType" });

            migrationBuilder.CreateIndex(
                name: "UX_NormalizedArtifacts_AnalysisRunId_StableId",
                schema: "dbo",
                table: "NormalizedArtifacts",
                columns: new[] { "AnalysisRunId", "StableId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId_IsRead_CreatedAtUtc",
                schema: "dbo",
                table: "Notifications",
                columns: new[] { "UserId", "IsRead", "CreatedAtUtc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_WorkspaceId",
                schema: "dbo",
                table: "Notifications",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "UX_PluginRuns_AnalysisRunId_PluginName",
                schema: "dbo",
                table: "PluginRuns",
                columns: new[] { "AnalysisRunId", "PluginName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId_FamilyId",
                schema: "dbo",
                table: "RefreshTokens",
                columns: new[] { "UserId", "FamilyId" });

            migrationBuilder.CreateIndex(
                name: "UX_RefreshTokens_TokenHash",
                schema: "dbo",
                table: "RefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportFindings_ForensicFindingId",
                schema: "dbo",
                table: "ReportFindings",
                column: "ForensicFindingId");

            migrationBuilder.CreateIndex(
                name: "UX_ReportFindings_ReportVersionId_ForensicFindingId",
                schema: "dbo",
                table: "ReportFindings",
                columns: new[] { "ReportVersionId", "ForensicFindingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reports_GeneratedByUserId",
                schema: "dbo",
                table: "Reports",
                column: "GeneratedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reports_InvestigationId_ReportType",
                schema: "dbo",
                table: "Reports",
                columns: new[] { "InvestigationId", "ReportType" });

            migrationBuilder.CreateIndex(
                name: "IX_Reports_ReviewedByUserId",
                schema: "dbo",
                table: "Reports",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportVersions_GeneratedByUserId",
                schema: "dbo",
                table: "ReportVersions",
                column: "GeneratedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ReportVersions_ReportId_VersionNumber",
                schema: "dbo",
                table: "ReportVersions",
                columns: new[] { "ReportId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScoreVersions_AnalysisRunId_IsCurrent",
                schema: "dbo",
                table: "ScoreVersions",
                columns: new[] { "AnalysisRunId", "IsCurrent" });

            migrationBuilder.CreateIndex(
                name: "IX_ScoreVersions_ForensicFindingId",
                schema: "dbo",
                table: "ScoreVersions",
                column: "ForensicFindingId");

            migrationBuilder.CreateIndex(
                name: "IX_TimelineEvents_ForensicFindingId",
                schema: "dbo",
                table: "TimelineEvents",
                column: "ForensicFindingId");

            migrationBuilder.CreateIndex(
                name: "IX_TimelineEvents_TimelineId_OccurredAtUtc",
                schema: "dbo",
                table: "TimelineEvents",
                columns: new[] { "TimelineId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Timelines_CreatedByUserId",
                schema: "dbo",
                table: "Timelines",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Timelines_InvestigationId",
                schema: "dbo",
                table: "Timelines",
                column: "InvestigationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UploadSessions_CreatedByUserId",
                schema: "dbo",
                table: "UploadSessions",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UploadSessions_EvidenceId_UploadSessionStatus",
                schema: "dbo",
                table: "UploadSessions",
                columns: new[] { "EvidenceId", "UploadSessionStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_UploadSessions_ExpiresAtUtc",
                schema: "dbo",
                table: "UploadSessions",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "UX_Users_Email",
                schema: "dbo",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserTokens_UserId_Purpose",
                schema: "dbo",
                table: "UserTokens",
                columns: new[] { "UserId", "Purpose" });

            migrationBuilder.CreateIndex(
                name: "UX_UserTokens_TokenHash",
                schema: "dbo",
                table: "UserTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceInvitations_AcceptedByUserId",
                schema: "dbo",
                table: "WorkspaceInvitations",
                column: "AcceptedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceInvitations_InvitedByUserId",
                schema: "dbo",
                table: "WorkspaceInvitations",
                column: "InvitedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceInvitations_WorkspaceId_Email",
                schema: "dbo",
                table: "WorkspaceInvitations",
                columns: new[] { "WorkspaceId", "Email" });

            migrationBuilder.CreateIndex(
                name: "UX_WorkspaceInvitations_TokenHash",
                schema: "dbo",
                table: "WorkspaceInvitations",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceMembers_InvitedByUserId",
                schema: "dbo",
                table: "WorkspaceMembers",
                column: "InvitedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkspaceMembers_UserId",
                schema: "dbo",
                table: "WorkspaceMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_WorkspaceMembers_WorkspaceId_UserId",
                schema: "dbo",
                table: "WorkspaceMembers",
                columns: new[] { "WorkspaceId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Workspaces_OwnerId",
                schema: "dbo",
                table: "Workspaces",
                column: "OwnerId");

            // Append-only enforcement for audit and chain-of-custody data. The API never issues
            // UPDATE or DELETE for these tables; the triggers make that true even for ad-hoc SQL.
            // Each CREATE TRIGGER runs through EXEC so the generated idempotent script can wrap it
            // in IF NOT EXISTS (CREATE TRIGGER must be the first statement in its batch).
            migrationBuilder.Sql(
                """
                EXEC(N'CREATE TRIGGER [dbo].[TR_AuditLogs_AppendOnly]
                ON [dbo].[AuditLogs]
                AFTER UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 51000, ''AuditLogs is append-only: UPDATE and DELETE are not permitted.'', 1;
                END;');
                """);

            migrationBuilder.Sql(
                """
                EXEC(N'CREATE TRIGGER [dbo].[TR_EvidenceCustodyLog_AppendOnly]
                ON [dbo].[EvidenceCustodyLog]
                AFTER UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 51000, ''EvidenceCustodyLog is append-only: UPDATE and DELETE are not permitted.'', 1;
                END;');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiMessages",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AiOutboxRequests",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AnalysisOutputs",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AnalysisStageEvents",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AuditLogs",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CaseAssignments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EvidenceCustodyLog",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "FindingEvidence",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InvestigationNotes",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "IocItems",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "JobRecords",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "NormalizedArtifacts",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Notifications",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PluginRuns",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RefreshTokens",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReportFindings",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ScoreVersions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TimelineEvents",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "UploadSessions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "UserTokens",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "WorkspaceInvitations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "WorkspaceMembers",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AiConversations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReportVersions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ForensicFindings",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Timelines",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Reports",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AnalysisRuns",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Investigations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Evidence",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Cases",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Workspaces",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "dbo");
        }
    }
}
