using AccessControl.Domain.Entities;
using AccessControl.Domain.Enums.ControllerActivity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.ControllerActivity;

/// <summary>
/// A controller transaction as reported (Gateway-written, append-only; docs/plans/step-9a-part1-controller-activity-log.md
/// §3.1). A persistence-only log record, not a domain entity (FEATURE-PATTERN "Domain declarations").
/// </summary>
internal sealed class ControllerTransactionRecord
{
    public const int TypeNameMaxLength = 60;

    public long Id { get; set; }
    public Guid? ScpId { get; set; }
    public int DriverScpNumber { get; set; }
    public int TransactionSerial { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public short SourceType { get; set; }
    public short SourceNumber { get; set; }
    public short TransactionType { get; set; }
    public string? TransactionTypeName { get; set; }
    public short TransactionCode { get; set; }
    public string? Detail { get; set; }
}

/// <summary>Any other driver reply, or a note of the Gateway about the driver or a controller (plan §3.2). Append-only.</summary>
internal sealed class DriverMessageRecord
{
    public const int ReplyTypeNameMaxLength = 60;
    public const int SummaryMaxLength = 500;

    public long Id { get; set; }
    public Guid? ScpId { get; set; }
    public int? DriverScpNumber { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public DriverMessageKind Kind { get; set; }
    public int? ReplyType { get; set; }
    public string? ReplyTypeName { get; set; }
    public bool IsProblem { get; set; }
    public string Summary { get; set; } = null!;
    public string? Detail { get; set; }
}

internal sealed class ControllerTransactionConfiguration : IEntityTypeConfiguration<ControllerTransactionRecord>
{
    public void Configure(EntityTypeBuilder<ControllerTransactionRecord> builder)
    {
        builder.ToTable("ControllerTransactions");
        builder.HasKey(transaction => transaction.Id);
        builder.Property(transaction => transaction.TransactionTypeName).HasMaxLength(ControllerTransactionRecord.TypeNameMaxLength);
        builder.HasOne<Scp>().WithMany().HasForeignKey(transaction => transaction.ScpId).OnDelete(DeleteBehavior.Restrict);

        // Re-reported transactions (303 −2 after a reconnect) must not be stored twice. Serials restart after a 301, so the
        // time is part of the key (as in CardReads). Filtered: unattributed rows (no controller record) are deduplicated
        // by the repository instead, so a NULL ScpId can never collide here and fail a whole batch.
        builder.HasIndex(transaction => new { transaction.ScpId, transaction.TransactionSerial, transaction.OccurredAtUtc })
            .IsUnique()
            .HasFilter("[ScpId] IS NOT NULL");

        // The Activity page: newest first (Id = arrival order), per controller and per type.
        builder.HasIndex(transaction => new { transaction.ScpId, transaction.Id });
        builder.HasIndex(transaction => new { transaction.TransactionType, transaction.Id });
    }
}

internal sealed class DriverMessageConfiguration : IEntityTypeConfiguration<DriverMessageRecord>
{
    public void Configure(EntityTypeBuilder<DriverMessageRecord> builder)
    {
        builder.ToTable("DriverMessages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.ReplyTypeName).HasMaxLength(DriverMessageRecord.ReplyTypeNameMaxLength);
        builder.Property(message => message.Summary).HasMaxLength(DriverMessageRecord.SummaryMaxLength);
        builder.Property(message => message.Kind).HasConversion<short>();
        builder.HasOne<Scp>().WithMany().HasForeignKey(message => message.ScpId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(message => new { message.ScpId, message.Id });
        builder.HasIndex(message => new { message.IsProblem, message.Id });
        builder.HasIndex(message => new { message.Kind, message.Id });
    }
}
