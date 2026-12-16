using AccessControl.Domain.Common;
using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.Locations;

internal sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public const string SiteCodeIndexName = "IX_Locations_OrganizationId_Code";
    public const string SiteNameIndexName = "IX_Locations_OrganizationId_Name";
    public const string InsideCodeIndexName = "IX_Locations_ParentId_Code";
    public const string InsideNameIndexName = "IX_Locations_ParentId_Name";
    public const string LevelCheckName = "CK_Locations_Level";
    private const string LiveSitesFilter = "[IsDeleted] = 0 AND [OrganizationId] IS NOT NULL";
    private const string LiveInsideFilter = "[IsDeleted] = 0 AND [ParentId] IS NOT NULL";

    public void Configure(EntityTypeBuilder<Location> builder)
    {
        // A site hangs under an organization, everything else under another location — never both, never neither.
        builder.ToTable("Locations", table => table.HasCheckConstraint(
            LevelCheckName,
            "([Level] = 1 AND [OrganizationId] IS NOT NULL AND [ParentId] IS NULL AND [SiteId] IS NULL)"
            + " OR ([Level] IN (2, 3, 4) AND [OrganizationId] IS NULL AND [ParentId] IS NOT NULL AND [SiteId] IS NOT NULL)"));
        builder.HasKey(location => location.Id);

        builder.Property(location => location.Level).HasConversion<int>();
        builder.Property(location => location.Code).HasMaxLength(CodedText.CodeMaxLength).IsRequired();
        builder.Property(location => location.Name).HasMaxLength(CodedText.NameMaxLength).IsRequired();
        builder.Property(location => location.Description).HasMaxLength(CodedText.DescriptionMaxLength);

        builder.HasOne<Organization>().WithMany().HasForeignKey(location => location.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Location>().WithMany().HasForeignKey(location => location.ParentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Location>().WithMany().HasForeignKey(location => location.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<City>().WithMany().HasForeignKey(location => location.CityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SecurityLevel>().WithMany().HasForeignKey(location => location.SecurityLevelId).OnDelete(DeleteBehavior.Restrict);

        // A code / name is unique among live siblings, so every building can have a "GF" (spec §3.8 rule 1).
        builder.HasIndex(location => new { location.OrganizationId, location.Code })
            .HasDatabaseName(SiteCodeIndexName).IsUnique().HasFilter(LiveSitesFilter);
        builder.HasIndex(location => new { location.OrganizationId, location.Name })
            .HasDatabaseName(SiteNameIndexName).IsUnique().HasFilter(LiveSitesFilter);
        builder.HasIndex(location => new { location.ParentId, location.Code })
            .HasDatabaseName(InsideCodeIndexName).IsUnique().HasFilter(LiveInsideFilter);
        builder.HasIndex(location => new { location.ParentId, location.Name })
            .HasDatabaseName(InsideNameIndexName).IsUnique().HasFilter(LiveInsideFilter);
    }
}
