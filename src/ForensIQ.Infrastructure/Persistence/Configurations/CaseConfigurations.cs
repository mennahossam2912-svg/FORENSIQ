using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class CaseConfiguration : IEntityTypeConfiguration<Case>
{
    public void Configure(EntityTypeBuilder<Case> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Cases", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Cases_CaseStatus", SqlConstraint.EnumIn<CaseStatus>("CaseStatus"));
            table.HasCheckConstraint("CK_Cases_Priority", SqlConstraint.EnumIn<CasePriority>("Priority"));
            table.HasCheckConstraint("CK_Cases_CaseNumber_NotBlank", "LEN([CaseNumber]) > 0");
            table.HasCheckConstraint("CK_Cases_Tags_Json", "[Tags] IS NULL OR ISJSON([Tags]) = 1");
        });
        builder.HasKey(@case => @case.Id);
        builder.Property(@case => @case.Id).UseIdentityColumn();

        builder.Property(@case => @case.CaseNumber)
            .IsRequired()
            .HasMaxLength(SchemaLimits.ShortText);
        builder.Property(@case => @case.Title)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Title);
        builder.Property(@case => @case.Description)
            .HasMaxLength(SchemaLimits.Description);
        builder.Property(@case => @case.ReferenceNumber)
            .HasMaxLength(64);
        builder.Property(@case => @case.Tags)
            .HasMaxLength(500);
        builder.Property(@case => @case.CaseStatus)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(@case => @case.Priority)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(CasePriority.Medium)
            // (-1) is not a valid priority; it marks "unset" so a real Low value is still persisted
            // while raw SQL inserts get the Medium database default.
            .HasSentinel((CasePriority)(-1));
        builder.Property(@case => @case.IsDeleted)
            .HasDefaultValue(false);
        builder.Property(@case => @case.RowVersion).IsRowVersion();

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(@case => @case.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_Cases_Workspaces_WorkspaceId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(@case => @case.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Cases_Users_CreatedByUserId");

        builder.HasIndex(@case => new { @case.WorkspaceId, @case.CaseNumber })
            .IsUnique()
            .HasDatabaseName("UX_Cases_WorkspaceId_CaseNumber");
        builder.HasIndex(@case => new { @case.WorkspaceId, @case.ReferenceNumber })
            .IsUnique()
            .HasFilter("[ReferenceNumber] IS NOT NULL")
            .HasDatabaseName("UX_Cases_WorkspaceId_ReferenceNumber");
        builder.HasIndex(@case => new { @case.WorkspaceId, @case.CaseStatus, @case.UpdatedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_Cases_WorkspaceId_CaseStatus_UpdatedAtUtc");
        builder.HasIndex(@case => @case.Title)
            .HasDatabaseName("IX_Cases_Title");
        builder.HasIndex(@case => @case.UpdatedAtUtc)
            .IsDescending()
            .HasDatabaseName("IX_Cases_UpdatedAtUtc");

        builder.HasQueryFilter(@case => !@case.IsDeleted);
    }
}

public sealed class CaseAssignmentConfiguration : IEntityTypeConfiguration<CaseAssignment>
{
    public void Configure(EntityTypeBuilder<CaseAssignment> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("CaseAssignments", "dbo");
        builder.HasKey(assignment => assignment.Id);
        builder.Property(assignment => assignment.Id).UseIdentityColumn();

        builder.Property(assignment => assignment.Notes)
            .HasMaxLength(1000);

        builder.HasOne<Case>()
            .WithMany()
            .HasForeignKey(assignment => assignment.CaseId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_CaseAssignments_Cases_CaseId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(assignment => assignment.InvestigatorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CaseAssignments_Users_InvestigatorId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(assignment => assignment.AssignedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CaseAssignments_Users_AssignedByUserId");

        builder.HasIndex(assignment => new { assignment.CaseId, assignment.InvestigatorId })
            .IsUnique()
            .HasDatabaseName("UX_CaseAssignments_CaseId_InvestigatorId");
        builder.HasIndex(assignment => new { assignment.InvestigatorId, assignment.CaseId })
            .HasDatabaseName("IX_CaseAssignments_InvestigatorId_CaseId");
    }
}
