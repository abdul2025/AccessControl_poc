using AccessControl.Domain.Common.Entities;
using AccessControl.Domain.Common.Results;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Domain.Entities;

/// <summary>
/// A card reader on one of an SIO's reader slots (command 112). Part of the <see cref="Scp"/> aggregate; created and
/// changed only through it. Interface settings are entered, not guessed.
/// </summary>
public sealed class Reader : BaseEntity
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const short MaxOsdpAddress = 3;   // osdp_flags bits 5-6 (SDK §6.7)

    private Reader()
    {
    }

    public Guid SioPanelId { get; private set; }

    /// <summary>Reader slot on its SIO (0 … reader slots - 1); reader 0 = READER 1 terminal (open item 14).</summary>
    public short Number { get; private set; }

    /// <summary>Short name: the one shown on every page (lists, drawings, access points, events).</summary>
    public string Name { get; private set; } = null!;

    /// <summary>Optional longer text (location, mounting, notes). Display only — not part of the published configuration.</summary>
    public string? Description { get; private set; }
    public ReaderModel Model { get; private set; }
    public ReaderInterface Interface { get; private set; }
    public short OsdpAddress { get; private set; }
    public OsdpBaudRate OsdpBaudRate { get; private set; }
    public bool SecureChannel { get; private set; }

    /// <summary>
    /// The reader has a keypad, so PIN modes can work at it. Follows the model (<see cref="KeypadOf"/>). Wiegand: sets command 112 keypad_mode (HID 4-bit format).
    /// OSDP: keys arrive over OSDP and 112 is unchanged; the flag only feeds the access point checks.
    /// </summary>
    public bool HasKeypad { get; private set; }

    /// <summary>Whether a model has a keypad; null when the model does not say (older records), so the user states it.</summary>
    public static bool? KeypadOf(ReaderModel model) => model switch
    {
        ReaderModel.Signo20 or ReaderModel.Signo40 => false,
        ReaderModel.Signo20K or ReaderModel.Signo40K or ReaderModel.Signo40T => true,
        _ => null,
    };

    internal static string NormalizeName(string? name) => (name ?? string.Empty).Trim();

    internal static Result<Reader> Create(
        Guid sioPanelId,
        short number,
        string name,
        ReaderModel model,
        ReaderInterface readerInterface,
        short osdpAddress,
        OsdpBaudRate osdpBaudRate,
        bool secureChannel,
        bool hasKeypad,
        string? description)
    {
        var reader = new Reader();
        var applied = reader.Apply(sioPanelId, number, name, model, readerInterface, osdpAddress, osdpBaudRate, secureChannel, hasKeypad, description);
        return applied.IsSuccess
            ? Result<Reader>.Success(reader)
            : Result<Reader>.Failure(applied.ErrorCode!, applied.ErrorMessage!);
    }

    internal Result Apply(
        Guid sioPanelId,
        short number,
        string name,
        ReaderModel model,
        ReaderInterface readerInterface,
        short osdpAddress,
        OsdpBaudRate osdpBaudRate,
        bool secureChannel,
        bool hasKeypad,
        string? description)
    {
        var trimmedName = NormalizeName(name);

        if (trimmedName.Length is 0 or > NameMaxLength)
        {
            return Invalid($"Short name is required and must be at most {NameMaxLength} characters.");
        }

        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedDescription is { Length: > DescriptionMaxLength })
        {
            return Invalid($"Description must be at most {DescriptionMaxLength} characters.");
        }

        if (!Enum.IsDefined(model))
        {
            return Invalid("Reader model is not valid.");
        }

        if (!Enum.IsDefined(readerInterface))
        {
            return Invalid("Reader interface is not valid.");
        }

        if (readerInterface == ReaderInterface.Osdp)
        {
            if (osdpAddress is < 0 or > MaxOsdpAddress)
            {
                return Invalid($"OSDP address must be between 0 and {MaxOsdpAddress}.");
            }

            if (!Enum.IsDefined(osdpBaudRate))
            {
                return Invalid("OSDP baud rate is not valid.");
            }

            // HasKeypad is kept for OSDP: it does not change command 112 (OSDP reports keys itself), but it tells the
            // access point checks whether a PIN mode can work at this reader.
        }
        else
        {
            // Wiegand has no address, speed or secure channel; keep neutral values so the record stays tidy.
            osdpAddress = 0;
            osdpBaudRate = OsdpBaudRate.Baud9600;
            secureChannel = false;
        }

        SioPanelId = sioPanelId;
        Number = number;
        Name = trimmedName;
        Description = trimmedDescription;
        Model = model;
        Interface = readerInterface;
        OsdpAddress = osdpAddress;
        OsdpBaudRate = osdpBaudRate;
        SecureChannel = secureChannel;
        HasKeypad = KeypadOf(model) ?? hasKeypad;
        return Result.Success();
    }

    private static Result Invalid(string message) => Result.Failure(Scp.ValidationErrorCode, message);
}
