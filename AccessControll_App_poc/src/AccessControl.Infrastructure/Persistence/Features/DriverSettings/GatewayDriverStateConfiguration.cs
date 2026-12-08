using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.DriverSettings;

internal sealed class GatewayDriverStateConfiguration : IEntityTypeConfiguration<GatewayDriverStateRecord>
{
    public void Configure(EntityTypeBuilder<GatewayDriverStateRecord> builder)
    {
        builder.ToTable("GatewayDriverStates");
        builder.HasKey(state => state.Id);
        builder.Property(state => state.Id).ValueGeneratedNever();

        builder.Property(state => state.DriverVersion).HasMaxLength(GatewayDriverStateRecord.DriverVersionMaxLength).IsUnicode(false).IsRequired();
        builder.Property(state => state.GatewayHost).HasMaxLength(GatewayDriverStateRecord.GatewayHostMaxLength).IsRequired();
        builder.Property(state => state.GatewayAddresses)
            .HasMaxLength(GatewayDriverStateRecord.GatewayAddressesMaxLength)
            .IsUnicode(false)
            .HasDefaultValue(string.Empty)
            .IsRequired();
        builder.Property(state => state.ChannelSecurity).HasMaxLength(GatewayDriverStateRecord.ChannelSecurityMaxLength).IsRequired();

        builder.Property(state => state.SdkVersion).HasMaxLength(GatewayDriverStateRecord.SdkVersionMaxLength).IsUnicode(false);
        builder.Property(state => state.SdkDriverPath).HasMaxLength(GatewayDriverStateRecord.SdkPathMaxLength);
        builder.Property(state => state.SdkDriverFileVersion).HasMaxLength(GatewayDriverStateRecord.SdkVersionMaxLength).IsUnicode(false);
        builder.Property(state => state.SdkDriverProductVersion).HasMaxLength(GatewayDriverStateRecord.SdkProductVersionMaxLength);
        builder.Property(state => state.SdkWrapperPath).HasMaxLength(GatewayDriverStateRecord.SdkPathMaxLength);
        builder.Property(state => state.SdkWrapperFileVersion).HasMaxLength(GatewayDriverStateRecord.SdkVersionMaxLength).IsUnicode(false);
        builder.Property(state => state.SdkWrapperAssemblyVersion).HasMaxLength(GatewayDriverStateRecord.SdkVersionMaxLength).IsUnicode(false);
    }
}
