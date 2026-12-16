using AccessControl.Domain.Common;
using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.SecurityLevels;

internal sealed class SecurityLevelConfiguration : IEntityTypeConfiguration<SecurityLevel>
{
    public const string CodeIndexName = "IX_SecurityLevels_Code";
    public const string NameIndexName = "IX_SecurityLevels_Name";
    private const string NotDeletedFilter = "[IsDeleted] = 0";

    public void Configure(EntityTypeBuilder<SecurityLevel> builder)
    {
        builder.ToTable("SecurityLevels");
        builder.HasKey(level => level.Id);

        builder.Property(level => level.Code).HasMaxLength(CodedText.CodeMaxLength).IsRequired();
        builder.Property(level => level.Name).HasMaxLength(CodedText.NameMaxLength).IsRequired();
        builder.Property(level => level.Description).HasMaxLength(CodedText.DescriptionMaxLength);

        // Rank has no unique index: swapping two levels in one save would violate it halfway.
        builder.HasIndex(level => level.Code).HasDatabaseName(CodeIndexName).IsUnique().HasFilter(NotDeletedFilter);
        builder.HasIndex(level => level.Name).HasDatabaseName(NameIndexName).IsUnique().HasFilter(NotDeletedFilter);
    }
}
