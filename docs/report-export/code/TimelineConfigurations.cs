using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class TimelineConfiguration : IEntityTypeConfiguration<Timeline>
{
    public void Configure(EntityTypeBuilder<Timeline> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Timelines", "dbo");
        builder.HasKey(timeline => timeline.Id);
        builder.Property(timeline => timeline.Id).UseIdentityColumn();

        builder.Property(timeline => timeline.Version)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Version);

        builder.HasOne<Investigation>()
            .WithMany()
            .HasForeignKey(timeline => timeline.InvestigationId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_Timelines_Investigations_InvestigationId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(timeline => timeline.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Timelines_Users_CreatedByUserId");

        builder.HasIndex(timeline => timeline.InvestigationId)
            .IsUnique()
            .HasDatabaseName("UX_Timelines_InvestigationId");
    }
}

public sealed class TimelineEventConfiguration : IEntityTypeConfiguration<TimelineEvent>
{
    public void Configure(EntityTypeBuilder<TimelineEvent> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("TimelineEvents", "dbo", table =>
        {
            table.HasCheckConstraint("CK_TimelineEvents_EventType", SqlConstraint.EnumIn<TimelineEventType>("TimelineEventType"));
            table.HasCheckConstraint("CK_TimelineEvents_SortOrder", SqlConstraint.NonNegative("SortOrder"));
        });
        builder.HasKey(@event => @event.Id);
        builder.Property(@event => @event.Id).UseIdentityColumn();

        builder.Property(@event => @event.TimelineEventType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(@event => @event.Title)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Title);
        builder.Property(@event => @event.Description)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Description);
        builder.Property(@event => @event.AttackTechniqueId)
            .HasMaxLength(SchemaLimits.TechniqueId);
        builder.Property(@event => @event.EvidenceReference)
            .HasMaxLength(200);

        builder.HasOne<Timeline>()
            .WithMany()
            .HasForeignKey(@event => @event.TimelineId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_TimelineEvents_Timelines_TimelineId");
        builder.HasOne<ForensicFinding>()
            .WithMany()
            .HasForeignKey(@event => @event.ForensicFindingId)
            .OnDelete(DeleteBehavior.NoAction)
            .HasConstraintName("FK_TimelineEvents_ForensicFindings_ForensicFindingId");

        builder.HasIndex(@event => new { @event.TimelineId, @event.OccurredAtUtc })
            .HasDatabaseName("IX_TimelineEvents_TimelineId_OccurredAtUtc");
        builder.HasIndex(@event => @event.ForensicFindingId)
            .HasDatabaseName("IX_TimelineEvents_ForensicFindingId");
    }
}
