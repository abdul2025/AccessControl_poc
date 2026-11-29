namespace AccessControl.Application.Features.ScpProvisioning;

public static class ScpProvisioningErrors
{
    public const string VersionNotFound = "ScpProvisioning.VersionNotFound";
    public const string VersionNotFoundMessage = "The published version no longer exists.";

    public const string AlreadyCompiled = "ScpProvisioning.AlreadyCompiled";
    public const string AlreadyCompiledMessage = "The version already has a command list; a published version is never recompiled.";
}
