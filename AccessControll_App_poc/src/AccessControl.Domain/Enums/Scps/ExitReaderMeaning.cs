namespace AccessControl.Domain.Enums.Scps;

/// <summary>What a badge at the exit reader means (spec §3.8 rule 5). Access levels use it from stage L3.</summary>
public enum ExitReaderMeaning
{
    /// <summary>Anyone allowed in may go out.</summary>
    Leaving = 1,

    /// <summary>The reader enters the location the access point comes from, so it needs access to that location.</summary>
    EnteringFrom = 2,
}
