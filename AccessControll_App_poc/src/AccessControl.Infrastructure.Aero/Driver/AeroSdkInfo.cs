using System.Diagnostics;
using System.Reflection;
using AccessControl.Application.Features.DriverSettings.DTOs;
using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Driver;

/// <summary>
/// Which HID Aero SDK this process runs (spec §2.1): the <c>AeroSdkVersion</c> it was built with (assembly metadata
/// written by this project's csproj) and the versions of the two files actually loaded — the native driver next to the
/// executable and the wrapper assembly.
/// </summary>
internal static class AeroSdkInfo
{
    public const string SdkVersionMetadataKey = "AeroSdkVersion";

    public static DriverSdkDto Read()
    {
        var sdkVersion = typeof(AeroSdkInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == SdkVersionMetadataKey)?.Value;

        var driverPath = Path.Combine(AppContext.BaseDirectory, NativeDriverGuard.NativeDriverFileName);
        var driver = File.Exists(driverPath) ? FileVersionInfo.GetVersionInfo(driverPath) : null;

        var wrapperAssembly = typeof(SCPDLL).Assembly;
        var wrapperPath = string.IsNullOrEmpty(wrapperAssembly.Location) ? null : wrapperAssembly.Location;
        var wrapper = wrapperPath is null ? null : FileVersionInfo.GetVersionInfo(wrapperPath);

        return new DriverSdkDto(
            sdkVersion,
            driver is null ? null : driverPath,
            Clean(driver?.FileVersion),
            Clean(driver?.ProductVersion),
            wrapperPath,
            Clean(wrapper?.FileVersion),
            wrapperAssembly.GetName().Version?.ToString());
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
