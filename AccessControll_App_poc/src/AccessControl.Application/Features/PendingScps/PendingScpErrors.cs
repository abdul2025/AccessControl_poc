namespace AccessControl.Application.Features.PendingScps;

public static class PendingScpErrors
{
    public const string NotFound = "PendingScp.NotFound";
    public const string NotFoundMessage = "The controller is no longer in the list.";

    public const string ScpNotFound = "PendingScp.ScpNotFound";
    public const string ScpNotFoundMessage = "The controller record no longer exists.";

    public const string AlreadyLinked = "PendingScp.AlreadyLinked";
    public const string AlreadyLinkedMessage = "This controller is already linked to a controller record.";

    public const string SerialTaken = "PendingScp.SerialTaken";
    public const string SerialTakenMessage = "Another controller record already has this serial number.";
}
