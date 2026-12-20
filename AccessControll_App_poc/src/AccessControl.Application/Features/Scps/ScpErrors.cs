using AccessControl.Domain.Catalog;
using ScpEntity = AccessControl.Domain.Entities.Scp;

namespace AccessControl.Application.Features.Scps;

public static class ScpErrors
{
    public const string NotFound = "Scp.NotFound";
    public const string Validation = ScpEntity.ValidationErrorCode;
    public const string NumberLocked = ScpEntity.NumberLockedErrorCode;
    public const string DuplicateNumber = "Scp.DuplicateNumber";
    public const string DuplicateSerial = "Scp.DuplicateSerial";
    public const string SerialLocked = "Scp.SerialLocked";
    public const string SerialLockedMessage =
        "The serial number cannot change: it identifies the physical controller — it came from an available controller or "
        + "the Gateway has matched it (spec §3.7 rule 4).";
    public const string ConnectionModeLocked = "Scp.ConnectionModeLocked";
    public const string ConnectionModeLockedMessage =
        "The connection mode cannot change: this controller's serial came from an available controller or the Gateway has "
        + "matched it, so it is fixed together with the serial.";
    public const string PendingNotAvailable = "Scp.PendingNotAvailable";
    public const string PendingNotAvailableMessage =
        "That controller is no longer available: it was linked, rejected or removed meanwhile. Close this form and check Available controllers.";
    public const string DuplicateName = "Scp.DuplicateName";
    public const string SiteNotFound = "Scp.SiteNotFound";
    public const string InstalledInNotInSite = "Scp.InstalledInNotInSite";
    public const string ConcurrencyConflict = "Scp.ConcurrencyConflict";
    public const string SioNotFound = ScpEntity.SioNotFoundErrorCode;
    public const string PointNotFound = ScpEntity.PointNotFoundErrorCode;
    public const string DuplicateSioNumber = ScpEntity.DuplicateSioNumberErrorCode;
    public const string DuplicateSioAddress = ScpEntity.DuplicateSioAddressErrorCode;
    public const string DuplicateSioName = ScpEntity.DuplicateSioNameErrorCode;
    public const string SioLimit = ScpEntity.SioLimitErrorCode;
    public const string InternalSio = ScpEntity.InternalSioErrorCode;
    public const string SioInUse = ScpEntity.SioInUseErrorCode;
    public const string ReaderNotFound = ScpEntity.ReaderNotFoundErrorCode;
    public const string DoorNotFound = ScpEntity.DoorNotFoundErrorCode;
    public const string DuplicateReaderNumber = ScpEntity.DuplicateReaderNumberErrorCode;
    public const string DuplicateReaderName = ScpEntity.DuplicateReaderNameErrorCode;
    public const string DuplicateDoorNumber = ScpEntity.DuplicateDoorNumberErrorCode;
    public const string DuplicateDoorName = ScpEntity.DuplicateDoorNameErrorCode;
    public const string ReaderInUse = ScpEntity.ReaderInUseErrorCode;
    public const string PointInUse = ScpEntity.PointInUseErrorCode;
    public const string DoorLimit = ScpEntity.DoorLimitErrorCode;
    public const string ReaderTerminal = ScpEntity.ReaderTerminalErrorCode;
    public const string DoorInputMonitored = ScpEntity.DoorInputMonitoredErrorCode;

    public const string SiteInUse = ScpEntity.SiteInUseErrorCode;
    public const string LeadsToNotInSite = "Scp.LeadsToNotInSite";
    public const string FromNotInSite = "Scp.FromNotInSite";

    /// <summary>The HID driver has no place left for this controller (command 11, spec §5.3).</summary>
    public const string DriverLimitReached = "Scp.DriverLimitReached";

    public const string VersionNotFound = "Scp.VersionNotFound";

    public const string NotFoundMessage = "The controller was not found.";
    public const string VersionNotFoundMessage = "This configuration version does not exist. Publish the controller first.";
    public const string DuplicateNumberMessage = "Another controller already uses this SCP number.";
    public const string DuplicateSerialMessage = "Another controller already uses this serial number.";
    public const string DuplicateNameMessage = "Another controller on this site already uses this name.";
    public const string SiteNotFoundMessage = "The selected site does not exist.";
    public const string InstalledInNotInSiteMessage = "Choose a location inside the selected site, or leave it empty.";
    public const string LocationNotInSiteMessage = "Choose a location in the controller's own site.";
    public const string ConcurrencyConflictMessage =
        "This controller was changed by someone else after you opened it. Reload and try again.";

    /// <param name="exceeded">Which limit is exceeded and by what (<see cref="DriverUsage.FindExceededLimit"/>).</param>
    public static string DriverLimitReachedMessage(string exceeded) =>
        $"The Gateway has no place left for this controller: {exceeded} Raise the limit in command 11 on the Gateway driver page "
        + "and restart the Gateway, or remove controllers you do not need.";
}
