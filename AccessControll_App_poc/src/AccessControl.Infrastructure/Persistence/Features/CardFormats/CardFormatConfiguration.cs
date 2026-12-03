using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.CardFormats;

internal sealed class CardFormatConfiguration : IEntityTypeConfiguration<CardFormat>
{
    public const string NumberIndexName = "IX_CardFormats_Number";
    public const string NameIndexName = "IX_CardFormats_Name";
    private const string NotDeletedFilter = "[IsDeleted] = 0";

    public void Configure(EntityTypeBuilder<CardFormat> builder)
    {
        builder.ToTable("CardFormats", table =>
            table.HasCheckConstraint("CK_CardFormats_Number", $"[Number] BETWEEN {CardFormat.MinNumber} AND {CardFormat.MaxNumber}"));
        builder.HasKey(format => format.Id);

        builder.Property(format => format.Name).HasMaxLength(CardFormat.NameMaxLength).IsRequired();

        // A removed format's number and name can be used again; live formats keep them unique.
        builder.HasIndex(format => format.Number).HasDatabaseName(NumberIndexName).IsUnique().HasFilter(NotDeletedFilter);
        builder.HasIndex(format => format.Name).HasDatabaseName(NameIndexName).IsUnique().HasFilter(NotDeletedFilter);
    }
}
