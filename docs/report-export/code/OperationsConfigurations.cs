using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AuditLogs", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AuditLogs_AuditAction", SqlConstraint.EnumIn<AuditAction>("AuditAction"));
        });
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Id).UseIdentityColumn();

        builder.Property(log => log.AuditAction)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(40);
        builder.Property(log => log.EntityType)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(log => log.EntityId)
            .HasMaxLength(100);
        builder.Property(log => log.CorrelationId)
            .HasMaxLength(SchemaLimits.CorrelationId);
        builder.Property(log => log.IpAddress)
            .HasMaxLength(SchemaLimits.IpAddress);
        builder.Property(log => log.UserAgent)
            .HasMaxLength(SchemaLimits.UserAgent);
        builder.Property(log => log.DetailsJson)
            .HasColumnType("nvarchar(max)");

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(log => log.WorkspaceId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_AuditLogs_Workspaces_WorkspaceId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(log => log.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AuditLogs_Users_UserId");

        builder.HasIndex(log => new { log.WorkspaceId, log.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_AuditLogs_WorkspaceId_CreatedAtUtc");
        builder.HasIndex(log => new { log.UserId, log.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_AuditLogs_UserId_CreatedAtUtc");
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Notifications", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Notifications_Type", SqlConstraint.EnumIn<NotificationType>("Type"));
        });
        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.Id).UseIdentityColumn();

        builder.Property(notification => notification.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(40);
        builder.Property(notification => notification.Title)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Name);
        builder.Property(notification => notification.Body)
            .IsRequired()
            .HasMaxLength(2000);
        builder.Property(notification => notification.TargetType)
            .HasMaxLength(50);
        builder.Property(notification => notification.TargetId)
            .HasMaxLength(100);
        builder.Property(notification => notification.IsRead)
            .HasDefaultValue(false);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(notification => notification.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Notifications_Users_UserId");
        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(notification => notification.WorkspaceId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_Notifications_Workspaces_WorkspaceId");

        builder.HasIndex(notification => new { notification.UserId, notification.IsRead, notification.CreatedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_Notifications_UserId_IsRead_CreatedAtUtc");
    }
}

public sealed class JobRecordConfiguration : IEntityTypeConfiguration<JobRecord>
{
    public void Configure(EntityTypeBuilder<JobRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("JobRecords", "dbo", table =>
        {
            table.HasCheckConstraint("CK_JobRecords_JobType", SqlConstraint.EnumIn<JobType>("JobType"));
            table.HasCheckConstraint("CK_JobRecords_JobStatus", SqlConstraint.EnumIn<JobStatus>("JobStatus"));
            table.HasCheckConstraint("CK_JobRecords_AttemptCount", SqlConstraint.NonNegative("AttemptCount"));
            table.HasCheckConstraint("CK_JobRecords_MaxAttempts", "[MaxAttempts] > 0");
        });
        builder.HasKey(job => job.Id);
        builder.Property(job => job.Id).UseIdentityColumn();

        builder.Property(job => job.JobType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(40);
        builder.Property(job => job.JobStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(job => job.DeduplicationKey)
            .HasMaxLength(200);
        builder.Property(job => job.PayloadJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");
        builder.Property(job => job.LeaseOwner)
            .HasMaxLength(200);
        builder.Property(job => job.LastError)
            .HasMaxLength(SchemaLimits.Description);

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(job => job.WorkspaceId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_JobRecords_Workspaces_WorkspaceId");

        builder.HasIndex(job => new { job.JobStatus, job.ScheduledAtUtc })
            .HasDatabaseName("IX_JobRecords_JobStatus_ScheduledAtUtc");
        builder.HasIndex(job => job.LeaseExpiresAtUtc)
            .HasDatabaseName("IX_JobRecords_LeaseExpiresAtUtc");
        builder.HasIndex(job => job.DeduplicationKey)
            .IsUnique()
            .HasFilter("[DeduplicationKey] IS NOT NULL")
            .HasDatabaseName("UX_JobRecords_DeduplicationKey");
    }
}
