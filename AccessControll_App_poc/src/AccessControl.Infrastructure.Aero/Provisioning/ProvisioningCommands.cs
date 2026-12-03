using System.Globalization;
using HID.Aero.ScpdNet.Wrapper;

namespace AccessControl.Infrastructure.Aero.Provisioning;

/// <summary>
/// The verify and finish commands around a configuration download (spec §5.3 / §6.1; SDK §5.7, §5.14, §14.7–14.9).
/// Used both by the compiler (Commands page) and by <see cref="ConfigurationApplier"/>, so the preview is what is sent.
/// </summary>
public static class ProvisioningCommands
{
    // SDK §14.9 SCP structure IDs (SCPSID_*): the allocations 1107 sets for the hardware configuration.
    public const short StructureSio = 5;
    public const short StructureMonitorPoint = 6;
    public const short StructureControlPoint = 7;
    public const short StructureAcr = 8;

    /// <summary>DualPortControl (211) autosave commands: SDK §5.7.</summary>
    public const short SaveHostDatabase = 4;
    public const short SaveCardDatabase = 5;

    /// <summary>The structures 1853 reads back, with the count 1107 allocates for each (spec §6.3).</summary>
    public static IReadOnlyList<(short StructureType, string Name, int Allocated)> CheckedAllocations { get; } =
    [
        (StructureSio, "SIOs", ControllerAllocationDefaults.Sios),
        (StructureMonitorPoint, "monitor points", ControllerAllocationDefaults.MonitorPoints),
        (StructureControlPoint, "control points", ControllerAllocationDefaults.ControlPoints),
        (StructureAcr, "ACRs", ControllerAllocationDefaults.AccessControlReaders),
    ];

    /// <summary>1853: "1853 &lt;scp&gt; 4 5 6 7 8" — read the SIO, MP, CP and ACR allocations.</summary>
    public static CC_STRSRQ StructureStatusRequest(short scpNumber)
    {
        var ids = new short[32];
        for (var index = 0; index < CheckedAllocations.Count; index++)
        {
            ids[index] = CheckedAllocations[index].StructureType;
        }

        return new CC_STRSRQ { nScpID = scpNumber, nListLength = (short)CheckedAllocations.Count, nStructId = ids };
    }

    /// <summary>1851: "1851 &lt;scp&gt; 0 1" — read the first 64-byte block of Remote Memory Storage.</summary>
    public static CC_READ MarkerRead(short scpNumber) => new() { nScpID = scpNumber, nFirst = 0, nCount = 1 };

    /// <summary>1852 step 1 (allocate): "1852 &lt;scp&gt; 64 0 0 0".</summary>
    public static string MarkerAllocateText(short scpNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"1852 {scpNumber} {ConfigMarker.AreaSize} 0 0 0");

    /// <summary>1852 step 2 (write): "1852 &lt;scp&gt; 0 0 40 &lt;hex bytes&gt;" — two hex characters per byte, no separators.</summary>
    public static string MarkerWriteText(short scpNumber, ConfigMarker marker)
    {
        var bytes = marker.ToBytes();
        return string.Create(CultureInfo.InvariantCulture, $"1852 {scpNumber} 0 0 {bytes.Length} {Convert.ToHexString(bytes)}");
    }

    /// <summary>211: "211 &lt;scp&gt; 0 4" (host database) or "211 &lt;scp&gt; 0 5" (card database) — save to flash.</summary>
    public static CC_DUALPORTCONTROL SaveToFlash(short scpNumber, short database) =>
        new() { scp_number = scpNumber, nHcpDriver = 0, command = database };
}
