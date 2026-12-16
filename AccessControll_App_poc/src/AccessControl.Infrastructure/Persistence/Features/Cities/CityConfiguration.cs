using AccessControl.Domain.Common;
using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.Cities;

internal sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    public const string CodeIndexName = "IX_Cities_Code";
    public const string NameIndexName = "IX_Cities_Name";
    private const string NotDeletedFilter = "[IsDeleted] = 0";

    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("Cities");
        builder.HasKey(city => city.Id);

        builder.Property(city => city.Code).HasMaxLength(CodedText.CodeMaxLength).IsRequired();
        builder.Property(city => city.Name).HasMaxLength(CodedText.NameMaxLength).IsRequired();

        // Uniqueness applies to live rows only, so the code / name of a soft-deleted city can be reused.
        builder.HasIndex(city => city.Code).HasDatabaseName(CodeIndexName).IsUnique().HasFilter(NotDeletedFilter);
        builder.HasIndex(city => city.Name).HasDatabaseName(NameIndexName).IsUnique().HasFilter(NotDeletedFilter);
    }
}
