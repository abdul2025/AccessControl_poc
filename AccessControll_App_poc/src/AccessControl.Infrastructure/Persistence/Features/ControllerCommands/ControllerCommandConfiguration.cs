using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.ControllerCommands;

internal sealed class ControllerCommandConfiguration : IEntityTypeConfiguration<ControllerCommand>
{
    public void Configure(EntityTypeBuilder<ControllerCommand> builder)
    {
        builder.ToTable("ControllerCommands");
        builder.HasKey(command => command.Id);
        builder.Property(command => command.Id).ValueGeneratedOnAdd();

        builder.Property(command => command.Kind).HasConversion<int>();
        builder.Property(command => command.Status).HasConversion<int>();
        builder.Property(command => command.TargetName).HasMaxLength(ControllerCommand.TargetNameMaxLength).IsRequired();
        builder.Property(command => command.RequestedBy).HasMaxLength(ControllerCommand.RequestedByMaxLength);
        builder.Property(command => command.FailureReason).HasMaxLength(ControllerCommand.FailureReasonMaxLength);
        builder.Ignore(command => command.IsOpen);

        // Simulated card read (342 / 331): null for every other kind.
        builder.Property(command => command.CardRawHex).HasMaxLength(SimulatedCard.MaxRawHexLength).IsUnicode(false);
        builder.Ignore(command => command.SimulatedCard);

        // History of what was asked of a controller: controllers are only soft-deleted, so nothing cascades.
        builder.HasOne<Scp>().WithMany().HasForeignKey(command => command.ScpId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(command => new { command.ScpId, command.RequestedAtUtc }).HasDatabaseName("IX_ControllerCommands_ScpId_RequestedAtUtc");
        builder.HasIndex(command => command.Status).HasDatabaseName("IX_ControllerCommands_Status");
    }
}
