using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.PendingScps;

internal sealed class PendingScpConfiguration : IEntityTypeConfiguration<PendingScp>
{
    public const string SerialNumberIndexName = "IX_PendingScps_SerialNumber";

    public void Configure(EntityTypeBuilder<PendingScp> builder)
    {
        builder.ToTable("PendingScps");
        builder.HasKey(pending => pending.Id);
        builder.Property(pending => pending.Id).ValueGeneratedOnAdd();

        builder.Property(pending => pending.DeviceName).HasMaxLength(PendingScp.DeviceNameMaxLength).IsRequired();
        builder.Property(pending => pending.FirmwareVersion).HasMaxLength(PendingScp.FirmwareMaxLength).IsRequired();
        builder.Property(pending => pending.MacAddress).HasMaxLength(PendingScp.MacMaxLength).IsUnicode(false).IsRequired();
        builder.Property(pending => pending.Status).HasConversion<int>();
        builder.Property(pending => pending.ConnectionMode).HasConversion<int>();
        builder.Property(pending => pending.IpAddress).HasMaxLength(Scp.HostMaxLength);
        builder.Property(pending => pending.LastConnectionError).HasMaxLength(PendingScp.ConnectionErrorMaxLength);

        // One row per physical controller. Filtered by EF to rows with a serial: an IP Server controller has none until
        // it answers.
        builder.HasIndex(pending => pending.SerialNumber).HasDatabaseName(SerialNumberIndexName).IsUnique();
    }
}
