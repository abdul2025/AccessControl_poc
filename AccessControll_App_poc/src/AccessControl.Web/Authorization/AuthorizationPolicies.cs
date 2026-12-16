using Microsoft.AspNetCore.Authorization;

namespace AccessControl.Web.Authorization;

/// <summary>
/// Named authorization policies. Sign-in is not built yet (spec §3.7 "Web access (later)"), so the policies allow
/// every request today; pages and actions already carry them, so restricting access later means changing the
/// requirement here, not the controllers (step 4c, decision D3).
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>Building the hardware structure of a controller and publishing configuration versions.</summary>
    public const string HardwareConfiguration = nameof(HardwareConfiguration);

    /// <summary>Organizations, locations and security levels.</summary>
    public const string LocationConfiguration = nameof(LocationConfiguration);

    public static void Add(AuthorizationOptions options)
    {
        options.AddPolicy(HardwareConfiguration, policy => policy.RequireAssertion(_ => true));
        options.AddPolicy(LocationConfiguration, policy => policy.RequireAssertion(_ => true));
    }
}
