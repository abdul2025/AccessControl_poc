using AccessControl.Application.Features.Scps;

namespace AccessControl.Application.Features.PendingScps;

public static class PendingScpErrors
{
    public const string NotFound = "PendingScp.NotFound";
    public const string NotFoundMessage = "The controller is no longer in the list.";

    public const string ScpNotFound = "PendingScp.ScpNotFound";
    public const string ScpNotFoundMessage = "The controller record no longer exists.";

    public const string AlreadyLinked = "PendingScp.AlreadyLinked";
    public const string AlreadyLinkedMessage = "This controller is already linked to a controller record.";

    public const string Validation = Domain.Entities.PendingScp.ValidationErrorCode;

    public const string AddressInUse = "PendingScp.AddressInUse";
    public const string AddressInListMessage = "This address is already in the list of available controllers.";

    public const string IpServerNotLinkable = "PendingScp.IpServerNotLinkable";
    public const string IpServerNotLinkableMessage = "An IP Server controller cannot be linked to an existing record. Create a controller from it.";

    public const string IpServerOnly = "PendingScp.IpServerOnly";
    public const string IpServerOnlyMessage = "Only an IP Server controller can be removed from the list. Reject an IP Client controller instead.";

    public const string SerialTaken = "PendingScp.SerialTaken";
    public const string SerialTakenMessage = "Another controller record already has this serial number.";

    /// <summary>The HID driver has no place left to contact an IP Server controller (command 11, spec §5.3).</summary>
    public const string DriverLimitReached = "PendingScp.DriverLimitReached";

    /// <param name="exceeded">Which limit is exceeded and by what.</param>
    public static string DriverLimitReachedMessage(string exceeded) => ScpErrors.DriverLimitReachedMessage(exceeded);
}
