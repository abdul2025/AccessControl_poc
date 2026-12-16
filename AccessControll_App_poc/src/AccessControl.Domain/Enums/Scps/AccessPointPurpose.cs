namespace AccessControl.Domain.Enums.Scps;

/// <summary>What an access point is for — lists, filters and reports only; it never changes a controller command.</summary>
public enum AccessPointPurpose
{
    MainEntrance = 1,
    SecondaryEntrance = 2,
    InternalDoor = 3,
    RoomDoor = 4,
    EmergencyExit = 5,
}
