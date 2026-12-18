using AccessControl.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.DriverSettings;

/// <summary>
/// The driver start commands 11 / 19 / 12 saved on the Web (spec §5.3). At most one live row: a unique filtered index
/// on a constant column makes a second first-save fail instead of creating a twin.
/// </summary>
internal sealed class DriverSettingsConfiguration : IEntityTypeConfiguration<Domain.Entities.DriverSettings>
{
    public const string SingleRowIndexName = "IX_GatewayDriverSettings_SingleRow";
    public const string SingleRowColumn = "SingleRow";

    public void Configure(EntityTypeBuilder<Domain.Entities.DriverSettings> builder)
    {
        builder.ToTable("GatewayDriverSettings", table =>
        {
            table.HasCheckConstraint("CK_GatewayDriverSettings_MaxChannels",
                $"[MaxChannels] BETWEEN {DriverCommandValues.MinLimit} AND {DriverCommandValues.MaxLimit}");
            table.HasCheckConstraint("CK_GatewayDriverSettings_MaxControllers",
                $"[MaxControllers] BETWEEN {DriverCommandValues.MinLimit} AND {DriverCommandValues.MaxLimit}");
            table.HasCheckConstraint("CK_GatewayDriverSettings_IpClientIdRange",
                $"[IpClientIdRangeLow] >= {DriverCommandValues.MinIpClientId} AND [IpClientIdRangeHigh] <= {DriverCommandValues.MaxIpClientId} AND [IpClientIdRangeLow] <= [IpClientIdRangeHigh]");
            table.HasCheckConstraint("CK_GatewayDriverSettings_Port",
                $"[Port] BETWEEN {DriverCommandValues.MinPort} AND {DriverCommandValues.MaxPort}");
        });
        builder.HasKey(settings => settings.Id);

        builder.Property<bool>(SingleRowColumn).HasDefaultValue(true);
        builder.HasIndex(SingleRowColumn).HasDatabaseName(SingleRowIndexName).IsUnique().HasFilter("[IsDeleted] = 0");

        builder.Ignore(settings => settings.Values);
        builder.Ignore(settings => settings.DisplayName);
    }
}
