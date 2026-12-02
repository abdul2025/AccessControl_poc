using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.Scps;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.ScpHardwareStatus;

/// <summary>
/// Live state of one part of a controller as last reported (Gateway-written, like ScpConnectionStates, so it never
/// conflicts with a user's edit). Codes are stored as the SDK reports them and read by HardwareStatusText:
/// <list type="bullet">
/// <item>SIO (Number 0): Status = com_status, Detail1 = ct_stat, Detail2 = pw_stat (404).</item>
/// <item>Input / Output / Reader: Status = ip_stat / op_stat / rdr_stat [Number] (404).</item>
/// <item>Door (Sio −1, Number = ACR): Status = door_status, Detail1 = ap_status, Detail2 = mode, Detail3 = strk_status (407).</item>
/// </list>
/// </summary>
internal sealed class ScpHardwareStateRecord
{
    public Guid ScpId { get; set; }
    public HardwareElementKind Kind { get; set; }
    public short Sio { get; set; }
    public short Number { get; set; }
    public short Status { get; set; }
    public short Detail1 { get; set; }
    public short Detail2 { get; set; }
    public short Detail3 { get; set; }
    public DateTimeOffset ReportedAtUtc { get; set; }
}

internal sealed class ScpHardwareStateConfiguration : IEntityTypeConfiguration<ScpHardwareStateRecord>
{
    public void Configure(EntityTypeBuilder<ScpHardwareStateRecord> builder)
    {
        builder.ToTable("ScpHardwareStates");
        builder.HasKey(state => new { state.ScpId, state.Kind, state.Sio, state.Number });
        builder.Property(state => state.Kind).HasConversion<byte>();
        builder.HasOne<Scp>().WithMany().HasForeignKey(state => state.ScpId).OnDelete(DeleteBehavior.Restrict);
    }
}
