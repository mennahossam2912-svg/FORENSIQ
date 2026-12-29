using ForensIQ.Core.Entities;
using ForensIQ.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace ForensIQ.Infrastructure.Persistence;

/// <summary>
/// Application database context. Every table is configured by one
/// <c>IEntityTypeConfiguration&lt;T&gt;</c> in <c>Persistence/Configurations</c>; the model is kept in
/// sync with <c>docs/erd.md</c> by a schema test.
/// </summary>
public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<UserToken> UserTokens => Set<UserToken>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Workspace> Workspaces => Set<Workspace>();

    public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();

    public DbSet<WorkspaceInvitation> WorkspaceInvitations => Set<WorkspaceInvitation>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Case> Cases => Set<Case>();

    public DbSet<CaseAssignment> CaseAssignments => Set<CaseAssignment>();

    public DbSet<Evidence> Evidence => Set<Evidence>();

    public DbSet<EvidenceCustodyLog> EvidenceCustodyLogs => Set<EvidenceCustodyLog>();

    public DbSet<UploadSession> UploadSessions => Set<UploadSession>();

    public DbSet<AnalysisRun> AnalysisRuns => Set<AnalysisRun>();

    public DbSet<PluginRun> PluginRuns => Set<PluginRun>();

    public DbSet<AnalysisStageEvent> AnalysisStageEvents => Set<AnalysisStageEvent>();

    public DbSet<AnalysisOutput> AnalysisOutputs => Set<AnalysisOutput>();

    public DbSet<NormalizedArtifact> NormalizedArtifacts => Set<NormalizedArtifact>();

    public DbSet<Investigation> Investigations => Set<Investigation>();

    public DbSet<InvestigationNote> InvestigationNotes => Set<InvestigationNote>();

    public DbSet<ForensicFinding> ForensicFindings => Set<ForensicFinding>();

    public DbSet<FindingEvidence> FindingEvidence => Set<FindingEvidence>();

    public DbSet<ScoreVersion> ScoreVersions => Set<ScoreVersion>();

    public DbSet<IocItem> IocItems => Set<IocItem>();

    public DbSet<Timeline> Timelines => Set<Timeline>();

    public DbSet<TimelineEvent> TimelineEvents => Set<TimelineEvent>();

    public DbSet<Report> Reports => Set<Report>();

    public DbSet<ReportVersion> ReportVersions => Set<ReportVersion>();

    public DbSet<ReportFinding> ReportFindings => Set<ReportFinding>();

    public DbSet<AiConversation> AiConversations => Set<AiConversation>();

    public DbSet<AiMessage> AiMessages => Set<AiMessage>();

    public DbSet<AiOutboxRequest> AiOutboxRequests => Set<AiOutboxRequest>();

    public DbSet<JobRecord> JobRecords => Set<JobRecord>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeConverter>()
            .HaveColumnType("datetime2(3)");

        base.ConfigureConventions(configurationBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
