using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Enums.Scps;

namespace AccessControl.Application.Features.Scps;

/// <summary>
/// Reads the status codes the controller reports (status replies 404 / 407). Every table here comes from the HID SDK
/// Specification (PLT-04238) — TypeSioComm transaction codes, the TypeCoS status byte, the reader-tamper status codes,
/// the TypeCoSDoor access-point byte, command 308 modes — cross-checked with HID's AeroChat sample (Description.cs).
/// Nothing is inferred beyond those tables; an unlisted code is shown as its number.
/// </summary>
public static class HardwareStatusText
{
    /// <summary>SIO <c>com_status</c>, encoded as TypeSioComm transaction codes.</summary>
    public static ElementStatusDto SioCommunication(short code, DateTimeOffset at) => code switch
    {
        1 => new(StatusTone.Offline, "Communication disabled by the host", at),
        2 => new(StatusTone.Offline, "Offline — no or bad response from the board", at),
        3 => new(StatusTone.Fault, "Offline — the board identified itself as a different model", at),
        4 => new(StatusTone.Fault, "Offline — command too long", at),
        5 => new(StatusTone.Ok, "Online", at),
        _ => new(StatusTone.Unknown, $"Status code {code}", at),
    };

    /// <summary>
    /// TypeCoS status byte: bits 0-2 = state, 0x08 offline, 0x10 masked, 0x20 local mask (entry / exit delay),
    /// 0x40 entry delay, 0x80 not attached. Used for inputs, relays, cabinet tamper, power and door contacts.
    /// </summary>
    public static ElementStatusDto ChangeOfState(short status, DateTimeOffset at, bool isRelay = false)
    {
        if ((status & 0x80) != 0)
        {
            return new(StatusTone.Unknown, "Not attached", at);
        }

        if ((status & 0x08) != 0)
        {
            return new(StatusTone.Offline, "Offline — no valid communication with the point", at);
        }

        var (tone, text) = (status & 0x07) switch
        {
            0 => (StatusTone.Ok, isRelay ? "Off" : "Normal"),
            1 => (StatusTone.Active, isRelay ? "On" : "Active"),
            2 => (StatusTone.Fault, "Ground fault"),
            3 => (StatusTone.Fault, "Short circuit"),
            4 => (StatusTone.Fault, "Open circuit"),
            5 => (StatusTone.Fault, "Foreign voltage"),
            6 => (StatusTone.Fault, "Non-settling error"),
            _ => (StatusTone.Fault, "Supervisory fault"),
        };

        if ((status & 0x10) != 0)
        {
            text += " · masked";
        }

        if ((status & 0x40) != 0)
        {
            text += " · entry delay";
        }

        return new(tone, text, at);
    }

    /// <summary>
    /// Reader tamper status (special codes for serial / OSDP readers, SDK TypeCoS notes). A Wiegand reader never talks back,
    /// so the controller cannot supervise it: it reports "no communication" for a working Wiegand reader exactly as for an
    /// empty terminal (bench X1100A, 2026-12-23: code 8 on all four reader slots). That is shown as not supervised, not offline.
    /// </summary>
    public static ElementStatusDto ReaderTamper(short status, DateTimeOffset at, ReaderInterface readerInterface) =>
        readerInterface == ReaderInterface.Wiegand
            ? new(StatusTone.Unknown, "Not supervised (Wiegand) — the controller only sees this reader when a card is read", at)
            : ReaderTamper(status, at);

    /// <summary>Reader tamper status (special codes for serial / OSDP readers, SDK TypeCoS notes).</summary>
    public static ElementStatusDto ReaderTamper(short status, DateTimeOffset at) => status switch
    {
        0 => new(StatusTone.Ok, "Online", at),
        1 => new(StatusTone.Warning, "Online — reader tamper active", at),
        3 => new(StatusTone.Offline, "Communication broken (reader offline)", at),
        8 => new(StatusTone.Offline, "Offline", at),
        128 => new(StatusTone.Unknown, "Not attached", at),
        _ => new(StatusTone.Unknown, $"Status code {status}", at),
    };

    /// <summary>
    /// A door from 407: <paramref name="mode"/> (command 308 modes), <paramref name="apStatus"/> (TypeCoSDoor access-point
    /// byte) and <paramref name="doorStatus"/> (TypeCoS byte of the door contact).
    /// </summary>
    public static ElementStatusDto Door(short mode, short apStatus, short doorStatus, bool hasContact, DateTimeOffset at)
    {
        if (mode == 0)
        {
            return new(StatusTone.Unknown, "Not configured on the controller", at);
        }

        var parts = new List<string> { AcrMode(mode) };
        var tone = StatusTone.Ok;

        if ((apStatus & 0x04) != 0)
        {
            parts.Add("FORCED OPEN");
            tone = StatusTone.Fault;
        }

        if ((apStatus & 0x10) != 0)
        {
            parts.Add("HELD OPEN");
            tone = StatusTone.Fault;
        }
        else if ((apStatus & 0x40) != 0)
        {
            parts.Add("held-open pre-alarm");
            tone = tone == StatusTone.Fault ? tone : StatusTone.Warning;
        }

        if ((apStatus & 0x01) != 0)
        {
            parts.Add("unlocked");
            tone = tone == StatusTone.Ok ? StatusTone.Active : tone;
        }

        if ((apStatus & 0x02) != 0)
        {
            parts.Add("access cycle in progress");
        }

        if (hasContact)
        {
            var contact = ChangeOfState(doorStatus, at);
            parts.Add(contact.Tone switch
            {
                StatusTone.Ok => "closed",
                StatusTone.Active => "open",
                _ => $"contact: {contact.Text.ToLowerInvariant()}",
            });
            if (contact.Tone is StatusTone.Fault or StatusTone.Offline && tone is StatusTone.Ok or StatusTone.Active)
            {
                tone = StatusTone.Warning;
            }
        }

        return new(tone, string.Join(" · ", parts), at);
    }

    /// <summary>Command 308 ACR modes.</summary>
    public static string AcrMode(short mode) => mode switch
    {
        1 => "Disabled",
        2 => "Unlocked",
        3 => "Locked",
        4 => "Facility code only",
        5 => "Card only",
        6 => "PIN only",
        7 => "Card and PIN",
        8 => "Card or PIN",
        _ => $"Mode {mode}",
    };
}
