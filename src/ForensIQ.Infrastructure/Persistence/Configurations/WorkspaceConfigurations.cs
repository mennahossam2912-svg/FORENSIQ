using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class WorkspaceConfiguration : IEntityTypeConfiguration<Workspace>
{
    public void Configure(EntityTypeBuilder<Workspace> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Workspaces", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Workspaces_WorkspaceType", SqlConstraint.EnumIn<WorkspaceType>("WorkspaceType"));
        });
        builder.HasKey(workspace => workspace.Id);
        builder.Property(workspace => workspace.Id).UseIdentityColumn();

        builder.Property(workspace => workspace.Name)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Name);
        builder.Property(workspace => workspace.WorkspaceType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(workspace => workspace.IsDeleted)
            .HasDefaultValue(false);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(workspace => workspace.OwnerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Workspaces_Users_OwnerId");

        builder.HasQueryFilter(workspace => !workspace.IsDeleted);
    }
}

public sealed class WorkspaceMemberConfiguration : IEntityTypeConfiguration<WorkspaceMember>
{
    public void Configure(EntityTypeBuilder<WorkspaceMember> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("WorkspaceMembers", "dbo", table =>
        {
            table.HasCheckConstraint("CK_WorkspaceMembers_Role", SqlConstraint.EnumIn<WorkspaceRole>("Role"));
        });
        builder.HasKey(member => member.Id);
        builder.Property(member => member.Id).UseIdentityColumn();

        builder.Property(member => member.Role)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(member => member.IsActive)
            .HasDefaultValue(true);

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(member => member.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_WorkspaceMembers_Workspaces_WorkspaceId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(member => member.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_WorkspaceMembers_Users_UserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(member => member.InvitedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_WorkspaceMembers_Users_InvitedByUserId");

        builder.HasIndex(member => new { member.WorkspaceId, member.UserId })
            .IsUnique()
            .HasDatabaseName("UX_WorkspaceMembers_WorkspaceId_UserId");
        builder.HasIndex(member => member.UserId)
            .HasDatabaseName("IX_WorkspaceMembers_UserId");
    }
}

public sealed class WorkspaceInvitationConfiguration : IEntityTypeConfiguration<WorkspaceInvitation>
{
    public void Configure(EntityTypeBuilder<WorkspaceInvitation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("WorkspaceInvitations", "dbo", table =>
        {
            table.HasCheckConstraint("CK_WorkspaceInvitations_Role", SqlConstraint.EnumIn<WorkspaceRole>("Role"));
        });
        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.Id).UseIdentityColumn();

        builder.Property(invitation => invitation.Email)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Email);
        builder.Property(invitation => invitation.Role)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(invitation => invitation.TokenHash)
            .IsRequired()
            .HasMaxLength(SchemaLimits.TokenHash);

        builder.HasOne<Workspace>()
            .WithMany()
            .HasForeignKey(invitation => invitation.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_WorkspaceInvitations_Workspaces_WorkspaceId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(invitation => invitation.InvitedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_WorkspaceInvitations_Users_InvitedByUserId");
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(invitation => invitation.AcceptedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_WorkspaceInvitations_Users_AcceptedByUserId");

        builder.HasIndex(invitation => invitation.TokenHash)
            .IsUnique()
            .HasDatabaseName("UX_WorkspaceInvitations_TokenHash");
        builder.HasIndex(invitation => new { invitation.WorkspaceId, invitation.Email })
            .HasDatabaseName("IX_WorkspaceInvitations_WorkspaceId_Email");
    }
}
