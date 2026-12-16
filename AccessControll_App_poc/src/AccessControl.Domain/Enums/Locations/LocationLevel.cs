namespace AccessControl.Domain.Enums.Locations;

/// <summary>Levels of the location tree, outermost first. Levels can be skipped, never reordered (spec §3.8 rule 1).</summary>
public enum LocationLevel
{
    Site = 1,
    Building = 2,

    /// <summary>A floor, wing or department; outdoors, a yard or parking.</summary>
    Area = 3,
    Room = 4,
}
