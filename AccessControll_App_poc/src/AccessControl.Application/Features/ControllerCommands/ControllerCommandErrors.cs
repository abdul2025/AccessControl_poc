using AccessControl.Domain.Entities;

namespace AccessControl.Application.Features.ControllerCommands;

public static class ControllerCommandErrors
{
    public const string NotFound = "ControllerCommand.NotFound";
    public const string Validation = ControllerCommand.ValidationErrorCode;
    public const string AlreadyOpen = "ControllerCommand.AlreadyOpen";

    public const string NotFoundMessage = "The controller or the reader was not found.";
    public const string ScpNotFoundMessage = "The controller was not found.";
    public const string AlreadyOpenMessage = "A request for this reader's access point is still waiting for the controller. Wait for it to finish.";
    public const string AccessPointBusyMessage = "A request for this access point is still waiting for the controller. Wait for it to finish.";
}
