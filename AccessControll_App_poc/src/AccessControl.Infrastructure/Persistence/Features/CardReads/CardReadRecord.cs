using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.CardReads;

/// <summary>
/// A card transaction as the controller reported it (Gateway-written, append-only; read by the Web's Card reads page).
/// Values are stored as reported (SDK §11.10.4–11.10.7) and interpreted by <c>CardReadText</c>.
/// </summary>
internal sealed class CardReadRecord
{
    public long Id { get; set; }
    public Guid ScpId { get; set; }
    public int TransactionSerial { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public short AcrNumber { get; set; }
    public short TransactionType { get; set; }
    public short TransactionCode { get; set; }
    public short? BitCount { get; set; }
    public byte[]? RawBits { get; set; }
    public short? FormatNumber { get; set; }
    public long? FacilityCode { get; set; }
    public long? CardNumber { get; set; }
    public long? IssueCode { get; set; }
}

internal sealed class CardReadConfiguration : IEntityTypeConfiguration<CardReadRecord>
{
    /// <summary>3:x carries at most bit_array[100] (SDK §11.10.4).</summary>
    public const int RawBitsMaxLength = 100;

    public void Configure(EntityTypeBuilder<CardReadRecord> builder)
    {
        builder.ToTable("CardReads");
        builder.HasKey(read => read.Id);
        builder.Property(read => read.RawBits).HasMaxLength(RawBitsMaxLength);
        builder.HasOne<Scp>().WithMany().HasForeignKey(read => read.ScpId).OnDelete(DeleteBehavior.Restrict);

        // A controller re-reports transactions it has not had acknowledged (after a reconnect, 303). The serial alone
        // is not enough: it starts again after a controller reset (301), so the time is part of the key.
        builder.HasIndex(read => new { read.ScpId, read.TransactionSerial, read.OccurredAtUtc }).IsUnique();
    }
}
