using ForensIQ.Core.Entities;
using ForensIQ.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForensIQ.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Users", "dbo");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).UseIdentityColumn();

        builder.Property(user => user.Name)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Name);
        builder.Property(user => user.Email)
            .IsRequired()
            .HasMaxLength(SchemaLimits.Email);
        builder.Property(user => user.PasswordHash)
            .IsRequired()
            .HasMaxLength(SchemaLimits.PasswordHash);
        builder.Property(user => user.AccessFailedCount)
            .HasDefaultValue(0);
        builder.Property(user => user.IsActive)
            .HasDefaultValue(true);

        builder.HasIndex(user => user.Email).IsUnique().HasDatabaseName("UX_Users_Email");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Users_AccessFailedCount", SqlConstraint.NonNegative("AccessFailedCount"));
            table.HasCheckConstraint("CK_Users_Email_NotBlank", "LEN([Email]) > 0");
        });
    }
}

public sealed class UserTokenConfiguration : IEntityTypeConfiguration<UserToken>
{
    public void Configure(EntityTypeBuilder<UserToken> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("UserTokens", "dbo", table =>
        {
            table.HasCheckConstraint("CK_UserTokens_Purpose", SqlConstraint.EnumIn<UserTokenPurpose>("Purpose"));
        });
        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).UseIdentityColumn();

        builder.Property(token => token.Purpose)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(token => token.TokenHash)
            .IsRequired()
            .HasMaxLength(SchemaLimits.TokenHash);
        builder.Property(token => token.CreatedByIp)
            .HasMaxLength(SchemaLimits.IpAddress);
        builder.Property(token => token.ConsumedByIp)
            .HasMaxLength(SchemaLimits.IpAddress);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_UserTokens_Users_UserId");

        builder.HasIndex(token => token.TokenHash).IsUnique().HasDatabaseName("UX_UserTokens_TokenHash");
        builder.HasIndex(token => new { token.UserId, token.Purpose })
            .HasDatabaseName("IX_UserTokens_UserId_Purpose");
    }
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("RefreshTokens", "dbo");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).UseIdentityColumn();

        builder.Property(token => token.TokenHash)
            .IsRequired()
            .HasMaxLength(SchemaLimits.TokenHash);
        builder.Property(token => token.ReplacedByTokenHash)
            .HasMaxLength(SchemaLimits.TokenHash);
        builder.Property(token => token.CreatedByIp)
            .HasMaxLength(SchemaLimits.IpAddress);
        builder.Property(token => token.RevokedByIp)
            .HasMaxLength(SchemaLimits.IpAddress);
        builder.Property(token => token.UserAgent)
            .HasMaxLength(SchemaLimits.UserAgent);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RefreshTokens_Users_UserId");

        builder.HasIndex(token => token.TokenHash).IsUnique().HasDatabaseName("UX_RefreshTokens_TokenHash");
        builder.HasIndex(token => new { token.UserId, token.FamilyId })
            .HasDatabaseName("IX_RefreshTokens_UserId_FamilyId");
    }
}
