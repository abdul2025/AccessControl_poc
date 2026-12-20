using System.Net;
using AccessControl.Domain.Catalog;
using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Domain.Entities;

/// <summary>
/// An HID Aero controller (SCP, shown to users as "Controller") and its desired configuration. Saving changes only the
/// database; the Gateway applies a published configuration to the hardware (docs/PROJECT_SPEC.md §3.7).
/// </summary>
public sealed partial class Scp : AuditableEntity, IHasDisplayName
{
    public const string ValidationErrorCode = "Scp.Validation";
    public const string NumberLockedErrorCode = "Scp.NumberLocked";
    public const string SioNotFoundErrorCode = "Scp.SioNotFound";
    public const string PointNotFoundErrorCode = "Scp.PointNotFound";
    public const string DuplicateSioNumberErrorCode = "Scp.DuplicateSioNumber";
    public const string DuplicateSioAddressErrorCode = "Scp.DuplicateSioAddress";
    public const string DuplicateSioNameErrorCode = "Scp.DuplicateSioName";
    public const string SioLimitErrorCode = "Scp.SioLimit";
    public const string InternalSioErrorCode = "Scp.InternalSio";
    public const int NameMaxLength = 150;
    public const int DescriptionMaxLength = 2000;
    public const int HostMaxLength = 253;
    public const short MinScpNumber = 2;
    public const string SerialLinkErrorCode = "Scp.SerialLink";

    /// <summary>
    /// Record numbers stay below the driver's IP Client fallback range (command 19, 10000–10999), so an unknown
    /// controller can never be given a number that belongs to a record (spec §5.0 rule 4, open item 16).
    /// </summary>
    public const short MaxScpNumber = 9999;
    public const int DefaultPort = 3001;

    private readonly List<SioPanel> _sioPanels = [];

    private Scp()
    {
    }

    public Guid SiteId { get; private set; }

    /// <summary>Where the controller is mounted, so a technician can find it. No effect on access (spec §3.8 rule 6).</summary>
    public Guid? InstalledInId { get; private set; }

    public string Name { get; private set; } = null!;
    public short ScpNumber { get; private set; }
    public ScpModel Model { get; private set; }
    public ConnectionMode ConnectionMode { get; private set; }

    /// <summary>
    /// Factory serial number reported by the controller in its ID report; how an IP Client controller is recognised.
    /// Optional: empty means "pre-registered, not yet adopted" — adoption of a pending controller fills it from the
    /// ID report. Typing it beforehand pre-registers the controller so it is matched on first connection (spec §3.7 rule 4).
    /// </summary>
    public int? SerialNumber { get; private set; }

    /// <summary>IP Server only: where the Gateway connects. IP Client controllers have no address here (spec §5.2.1).</summary>
    public string? IpAddress { get; private set; }

    public int? Port { get; private set; }
    public string? Description { get; private set; }
    public ScpAllocation Allocation { get; private set; } = null!;

    /// <summary>
    /// Latest published configuration version (1, 2, …), or <c>null</c> before the first publish. Only users change it;
    /// what the Gateway has applied is kept apart, in the controller's connection state, so the Gateway never touches
    /// this row (spec §3.7 rule 2; docs/plans/step-4-publish-and-provisioning.md §3.1).
    /// </summary>
    public int? PublishedVersion { get; private set; }

    public IReadOnlyList<SioPanel> SioPanels => _sioPanels;

    public string DisplayName => Name;

    /// <summary>The SCP number is programmed into the controller once a configuration is published (command 318).</summary>
    public bool CanChangeScpNumber => IsScpNumberChangeable(PublishedVersion);

    public static bool IsScpNumberChangeable(int? publishedVersion) => publishedVersion is null;

    /// <summary>
    /// Marks the current configuration as the next published version and returns its number. The caller stores the
    /// matching immutable <see cref="ScpConfigVersion"/> snapshot in the same save.
    /// </summary>
    public int Publish()
    {
        PublishedVersion = (PublishedVersion ?? 0) + 1;
        return PublishedVersion.Value;
    }

    public static Result<Scp> Create(
        Guid siteId,
        Guid? installedInId,
        string name,
        short scpNumber,
        ScpModel model,
        ConnectionMode connectionMode,
        int? serialNumber,
        string? ipAddress,
        int? port,
        string? description,
        int gmtOffsetSeconds,
        short pinDigits)
    {
        if (!HardwareCatalog.IsKnown(model))
        {
            return Result<Scp>.Failure(ValidationErrorCode, "Model is not valid.");
        }

        if (!ScpAllocation.IsValidGmtOffset(gmtOffsetSeconds))
        {
            return Result<Scp>.Failure(ValidationErrorCode, "Time zone offset must be between UTC-12 and UTC+14 in 15-minute steps.");
        }

        if (!ScpAllocation.IsValidPinDigits(pinDigits))
        {
            return Result<Scp>.Failure(ValidationErrorCode,
                $"PIN length must be between {ScpAllocation.MinPinDigits} and {ScpAllocation.MaxPinDigits} digits.");
        }

        var scp = new Scp
        {
            Model = model,
            Allocation = ScpAllocation.Default with { GmtOffsetSeconds = gmtOffsetSeconds, PinDigits = pinDigits },
        };

        var applied = scp.Apply(siteId, installedInId, name, scpNumber, connectionMode, serialNumber, ipAddress, port, description);
        if (applied.IsFailure)
        {
            return Result<Scp>.Failure(applied.ErrorCode!, applied.ErrorMessage!);
        }

        // Every controller has a built-in SIO; creating it here keeps the aggregate complete from the start.
        scp._sioPanels.Add(SioPanel.CreateInternal(HardwareCatalog.For(model).InternalSio));
        return Result<Scp>.Success(scp);
    }

    /// <summary>Changes everything except model and allocation, which are fixed at creation (spec §3.7 rule 4a).</summary>
    public Result Update(
        Guid siteId,
        Guid? installedInId,
        string name,
        short scpNumber,
        ConnectionMode connectionMode,
        int? serialNumber,
        string? ipAddress,
        int? port,
        string? description)
    {
        if (scpNumber != ScpNumber && !CanChangeScpNumber)
        {
            return Result.Failure(NumberLockedErrorCode, "The SCP number cannot change after the configuration has been published.");
        }

        // Access points and boards point to locations of this site, so the site cannot change under them (spec §3.8 rule 4).
        if (siteId != SiteId && (_doors.Count > 0 || _sioPanels.Any(panel => panel.InstalledInId is not null)))
        {
            return Result.Failure(SiteInUseErrorCode,
                "The site cannot change while this controller has access points, or boards with an \"Installed in\" location. Remove those first.");
        }

        return Apply(siteId, installedInId, name, scpNumber, connectionMode, serialNumber, ipAddress, port, description);
    }

    /// <summary>
    /// Links this record to a physical controller that called in (an available controller): its serial from the ID
    /// report goes onto the record, and the Gateway recognises the controller from its next call-in (spec §5.0).
    /// Only an IP Client record without a serial can be linked.
    /// </summary>
    public Result LinkSerial(int serialNumber)
    {
        if (ConnectionMode != ConnectionMode.IpClient)
        {
            return Result.Failure(SerialLinkErrorCode, "Only an IP Client controller can be linked to a controller that called in.");
        }

        if (SerialNumber is not null)
        {
            return Result.Failure(SerialLinkErrorCode, $"This controller is already linked to serial {SerialNumber}.");
        }

        if (serialNumber <= 0)
        {
            return Invalid("Serial number must be a positive number.");
        }

        SerialNumber = serialNumber;
        return Result.Success();
    }

    public static string NormalizeName(string? name) => (name ?? string.Empty).Trim();

    /// <summary>The lowest free external SIO number (1-31), or <c>null</c> when the controller is full.</summary>
    public short? NextFreeSioNumber() => NextFreeSioNumber(_sioPanels.Select(panel => panel.Number));

    /// <summary>Shared with read models so the suggestion and the rule cannot differ.</summary>
    public static short? NextFreeSioNumber(IEnumerable<short> usedNumbers)
    {
        var used = usedNumbers.ToHashSet();
        for (short number = 1; number < HardwareCatalog.MaxSiosPerScp; number++)
        {
            if (!used.Contains(number))
            {
                return number;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds an external X100 / X200 / X300 on an RS-485 port, with all its points (commands 108 / 109). At most 16 SIOs
    /// per port and 32 per controller; the address is unique on its port.
    /// </summary>
    public Result AddSio(short number, SioModel model, SioPort port, short address, string name, Guid? installedInId)
    {
        if (!HardwareCatalog.IsKnown(model) || model == HardwareCatalog.For(Model).InternalSio)
        {
            return Result.Failure(ValidationErrorCode, "Choose an external SIO model (X100, X200 or X300).");
        }

        if (port is not (SioPort.Rs485Port1 or SioPort.Rs485Port2))
        {
            return Result.Failure(ValidationErrorCode, "External SIOs connect to RS-485 port 1 or 2.");
        }

        if (address is < 0 or > SioPanel.MaxRs485Address)
        {
            return Result.Failure(ValidationErrorCode, $"RS-485 address must be between 0 and {SioPanel.MaxRs485Address}.");
        }

        if (number is < 1 or >= HardwareCatalog.MaxSiosPerScp)
        {
            return Result.Failure(ValidationErrorCode, $"SIO number must be between 1 and {HardwareCatalog.MaxSiosPerScp - 1}.");
        }

        if (_sioPanels.Count >= HardwareCatalog.MaxSiosPerScp
            || _sioPanels.Count(panel => panel.Port == port) >= HardwareCatalog.For(Model).MaxSiosPerRs485Port)
        {
            return Result.Failure(SioLimitErrorCode, "This port or controller already has the maximum number of SIOs.");
        }

        if (_sioPanels.Any(panel => panel.Number == number))
        {
            return Result.Failure(DuplicateSioNumberErrorCode, "Another SIO on this controller already uses this number.");
        }

        if (_sioPanels.Any(panel => panel.Port == port && panel.Address == address))
        {
            return Result.Failure(DuplicateSioAddressErrorCode, "Another SIO on this port already uses this address.");
        }

        var nameCheck = CheckSioName(name, excludeSioId: null);
        if (nameCheck.IsFailure)
        {
            return nameCheck;
        }

        _sioPanels.Add(SioPanel.CreateExternal(number, model, port, address, SioPanel.NormalizeName(name), installedInId));
        return Result.Success();
    }

    public Result UpdateSio(Guid sioId, string name, Guid? installedInId)
    {
        if (FindSio(sioId) is not { } panel)
        {
            return Result.Failure(SioNotFoundErrorCode, "The SIO was not found on this controller.");
        }

        var nameCheck = CheckSioName(name, excludeSioId: sioId);
        return nameCheck.IsFailure ? nameCheck : panel.Update(name, installedInId);
    }

    /// <summary>Removes an external SIO and its points. The built-in SIO is part of the controller and stays.</summary>
    public Result RemoveSio(Guid sioId)
    {
        if (FindSio(sioId) is not { } panel)
        {
            return Result.Failure(SioNotFoundErrorCode, "The SIO was not found on this controller.");
        }

        if (panel.IsInternal)
        {
            return Result.Failure(InternalSioErrorCode, "The controller's built-in SIO cannot be removed.");
        }

        if (IsSioInUse(panel))
        {
            return Result.Failure(SioInUseErrorCode, "A reader or access point uses this SIO. Remove or change them first.");
        }

        _sioPanels.Remove(panel);
        return Result.Success();
    }

    public Result UpdateInput(Guid inputId, string name, InputContact contact, bool supervised, bool monitored)
    {
        var input = _sioPanels.SelectMany(panel => panel.Inputs).FirstOrDefault(point => point.Id == inputId);
        if (input is null)
        {
            return Result.Failure(PointNotFoundErrorCode, "The input was not found on this controller.");
        }

        if (monitored && IsDoorInput(inputId))
        {
            return Result.Failure(DoorInputMonitoredErrorCode,
                "An access point uses this input as its door contact or exit button; the access point already reports it, so it cannot also be monitored.");
        }

        return input.Update(name, contact, supervised, monitored);
    }

    /// <summary>
    /// Normally closed / open and supervision of an input, edited together with the access point that uses it as door
    /// contact or exit button (the same values as on Inputs &amp; relays; name and monitoring are kept).
    /// </summary>
    public Result SetInputWiring(Guid inputId, InputContact contact, bool supervised)
    {
        var input = _sioPanels.SelectMany(panel => panel.Inputs).FirstOrDefault(point => point.Id == inputId);
        return input is null
            ? Result.Failure(PointNotFoundErrorCode, "The input was not found on this controller.")
            : input.SetWiring(contact, supervised);
    }

    public Result UpdateOutput(Guid outputId, string name, short pulseSeconds)
    {
        var output = _sioPanels.SelectMany(panel => panel.Outputs).FirstOrDefault(point => point.Id == outputId);
        return output is null
            ? Result.Failure(PointNotFoundErrorCode, "The output was not found on this controller.")
            : output.Update(name, pulseSeconds);
    }

    private SioPanel? FindSio(Guid sioId) => _sioPanels.FirstOrDefault(panel => panel.Id == sioId);

    private Result CheckSioName(string name, Guid? excludeSioId)
    {
        var trimmed = SioPanel.NormalizeName(name);
        if (trimmed.Length is 0 or > SioPanel.NameMaxLength)
        {
            return Result.Failure(ValidationErrorCode, $"SIO name is required and must be at most {SioPanel.NameMaxLength} characters.");
        }

        return _sioPanels.Any(panel => panel.Id != excludeSioId && string.Equals(panel.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            ? Result.Failure(DuplicateSioNameErrorCode, "Another SIO on this controller already uses this name.")
            : Result.Success();
    }

    private Result Apply(
        Guid siteId,
        Guid? installedInId,
        string name,
        short scpNumber,
        ConnectionMode connectionMode,
        int? serialNumber,
        string? ipAddress,
        int? port,
        string? description)
    {
        var trimmedName = NormalizeName(name);
        var trimmedHost = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        if (siteId == Guid.Empty)
        {
            return Invalid("Site is required.");
        }

        if (trimmedName.Length is 0 or > NameMaxLength)
        {
            return Invalid($"Name is required and must be at most {NameMaxLength} characters.");
        }

        if (scpNumber is < MinScpNumber or > MaxScpNumber)
        {
            return Invalid($"SCP number must be between {MinScpNumber} and {MaxScpNumber}.");
        }

        if (!Enum.IsDefined(connectionMode))
        {
            return Invalid("Connection mode is not valid.");
        }

        if (serialNumber is <= 0)
        {
            return Invalid("Serial number must be a positive number.");
        }

        if (trimmedDescription is { Length: > DescriptionMaxLength })
        {
            return Invalid($"Description must be at most {DescriptionMaxLength} characters.");
        }

        int? effectivePort = null;
        if (connectionMode == ConnectionMode.IpClient)
        {
            // The controller calls the Gateway and is recognised by serial number (from its ID report), so it needs no
            // address here. The serial may still be empty: the record is then linked by adopting a pending controller.
            trimmedHost = null;
        }
        else
        {
            if (trimmedHost is null || trimmedHost.Length > HostMaxLength || !IsValidHost(trimmedHost))
            {
                return Invalid("A valid IP address or host name is required for an IP Server controller.");
            }

            effectivePort = port ?? DefaultPort;
            if (effectivePort is < 1 or > 65535)
            {
                return Invalid("Port must be between 1 and 65535.");
            }
        }

        SiteId = siteId;
        InstalledInId = installedInId;
        Name = trimmedName;
        ScpNumber = scpNumber;
        ConnectionMode = connectionMode;
        SerialNumber = serialNumber;
        IpAddress = trimmedHost;
        Port = effectivePort;
        Description = trimmedDescription;

        return Result.Success();
    }

    public static bool IsValidHost(string host) =>
        IPAddress.TryParse(host, out _) || Uri.CheckHostName(host) == UriHostNameType.Dns;

    private static Result Invalid(string message) => Result.Failure(ValidationErrorCode, message);
}
