namespace AccessControl.Domain.Enums.Scps;

/// <summary>
/// How a reader talks to the controller (command 112). Both are required and equally supported; every reader has its own
/// choice (spec §7.1).
/// </summary>
public enum ReaderInterface
{
    Osdp = 1,
    Wiegand = 2,
}
