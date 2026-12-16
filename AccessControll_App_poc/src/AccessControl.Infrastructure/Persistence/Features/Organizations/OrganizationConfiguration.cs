using AccessControl.Domain.Common;
using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.Organizations;

internal sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public const string CodeIndexName = "IX_Organizations_Code";
    public const string NameIndexName = "IX_Organizations_Name";
    private const string NotDeletedFilter = "[IsDeleted] = 0";

    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("Organizations");
        builder.HasKey(organization => organization.Id);

        builder.Property(organization => organization.Code).HasMaxLength(CodedText.CodeMaxLength).IsRequired();
        builder.Property(organization => organization.Name).HasMaxLength(CodedText.NameMaxLength).IsRequired();
        builder.Property(organization => organization.Description).HasMaxLength(CodedText.DescriptionMaxLength);

        // Uniqueness applies to live rows only, so the code / name of a soft-deleted organization can be reused.
        builder.HasIndex(organization => organization.Code).HasDatabaseName(CodeIndexName).IsUnique().HasFilter(NotDeletedFilter);
        builder.HasIndex(organization => organization.Name).HasDatabaseName(NameIndexName).IsUnique().HasFilter(NotDeletedFilter);
    }
}
