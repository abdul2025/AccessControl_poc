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
    }
}
