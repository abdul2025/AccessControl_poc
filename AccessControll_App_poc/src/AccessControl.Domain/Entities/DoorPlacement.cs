using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Domain.Entities;

/// <summary>The two locations an access point connects and what it is for (spec §3.8 rules 4-5). Never sent to a controller.</summary>
/// <param name="LeadsToOrder">1 for the first access point into the location, 2 for the second, …; part of the generated name.</param>
/// <param name="FromId">Empty = outside.</param>
/// <param name="ExitMeaning">Used only with an exit reader; empty = leaving.</param>
public sealed record DoorPlacement(
    Guid LeadsToId,
    short LeadsToOrder,
    Guid? FromId,
    AccessPointPurpose Purpose,
    ExitReaderMeaning? ExitMeaning,
    bool CountsForAttendance);
