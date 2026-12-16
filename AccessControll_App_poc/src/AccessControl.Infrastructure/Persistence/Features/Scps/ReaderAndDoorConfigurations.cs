using AccessControl.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AccessControl.Infrastructure.Persistence.Features.Scps;

internal sealed class ReaderConfiguration : IEntityTypeConfiguration<Reader>
{
    public void Configure(EntityTypeBuilder<Reader> builder)
    {
        builder.ToTable("Readers");
        builder.HasKey(reader => reader.Id);

        builder.Property(reader => reader.Name).HasMaxLength(Reader.NameMaxLength).IsRequired();
        builder.Property(reader => reader.Description).HasMaxLength(Reader.DescriptionMaxLength);
        builder.Property(reader => reader.Model).HasConversion<int>();
        builder.Property(reader => reader.Interface).HasConversion<int>();
        builder.Property(reader => reader.OsdpBaudRate).HasConversion<int>();

        // Same aggregate: the controller cascade is the only delete path; the SIO link must not cascade too
        // (SQL Server rejects multiple cascade paths, and the domain refuses to remove an SIO that has readers).
        builder.HasOne<SioPanel>().WithMany().HasForeignKey(reader => reader.SioPanelId).OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(nameof(Reader.SioPanelId), nameof(Reader.Number)).HasDatabaseName("IX_Readers_SioPanelId_Number").IsUnique();
        builder.HasIndex("ScpId", nameof(Reader.Name)).HasDatabaseName("IX_Readers_ScpId_Name").IsUnique();
    }
}

internal sealed class DoorConfiguration : IEntityTypeConfiguration<Door>
{
    public const string LeadsToOrderIndexName = "IX_Doors_LeadsToId_LeadsToOrder";

    public void Configure(EntityTypeBuilder<Door> builder)
    {
        builder.ToTable("Doors");
        builder.HasKey(door => door.Id);

        builder.Property(door => door.Name).HasMaxLength(Door.NameMaxLength).IsRequired();
        builder.Property(door => door.AccessMode).HasConversion<int>();
        builder.Property(door => door.ExitAccessMode).HasConversion<int?>();
        builder.Property(door => door.Type).HasConversion<int>();
        builder.Property(door => door.Purpose).HasConversion<int>();
        builder.Property(door => door.ExitMeaning).HasConversion<int?>();

        // The locations it connects (spec §3.8 rule 4). The number into a location is part of the generated name, so two
        // access points can never share it; it is emptied when the controller is deleted.
        builder.HasOne<Location>().WithMany().HasForeignKey(door => door.LeadsToId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Location>().WithMany().HasForeignKey(door => door.FromId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(door => new { door.LeadsToId, door.LeadsToOrder }).HasDatabaseName(LeadsToOrderIndexName).IsUnique()
            .HasFilter("[LeadsToOrder] IS NOT NULL");

        // References inside the controller aggregate never cascade; the domain keeps them consistent.
        builder.HasOne<Reader>().WithMany().HasForeignKey(door => door.EntryReaderId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Reader>().WithMany().HasForeignKey(door => door.ExitReaderId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<OutputPoint>().WithMany().HasForeignKey(door => door.LockOutputId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<InputPoint>().WithMany().HasForeignKey(door => door.DoorContactInputId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<InputPoint>().WithMany().HasForeignKey(door => door.ExitButtonInputId).OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex("ScpId", nameof(Door.Number)).HasDatabaseName("IX_Doors_ScpId_Number").IsUnique();
        builder.HasIndex("ScpId", nameof(Door.Name)).HasDatabaseName("IX_Doors_ScpId_Name").IsUnique();

        // Exit readers' paired ACRs are unique per controller; that they never equal a door number is a domain rule.
        builder.HasIndex("ScpId", nameof(Door.ExitAcrNumber)).HasDatabaseName("IX_Doors_ScpId_ExitAcrNumber").IsUnique()
            .HasFilter("[ExitAcrNumber] IS NOT NULL");

        // One door per reader / lock / input — the database backs up the domain rule.
        builder.HasIndex(door => door.EntryReaderId).HasDatabaseName("IX_Doors_EntryReaderId").IsUnique();
        builder.HasIndex(door => door.ExitReaderId).HasDatabaseName("IX_Doors_ExitReaderId").IsUnique().HasFilter("[ExitReaderId] IS NOT NULL");
        builder.HasIndex(door => door.LockOutputId).HasDatabaseName("IX_Doors_LockOutputId").IsUnique();
        builder.HasIndex(door => door.DoorContactInputId).HasDatabaseName("IX_Doors_DoorContactInputId").IsUnique().HasFilter("[DoorContactInputId] IS NOT NULL");
        builder.HasIndex(door => door.ExitButtonInputId).HasDatabaseName("IX_Doors_ExitButtonInputId").IsUnique().HasFilter("[ExitButtonInputId] IS NOT NULL");
    }
}
