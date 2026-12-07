using System.Text;
using AccessControl.Application.Features.CardReads;
using AccessControl.Application.Features.CardReads.DTOs;
using AccessControl.Application.Features.ControllerCommands.DTOs;
using AccessControl.Domain.Catalog;

namespace AccessControl.Web.Features.CardReads.Models;

/// <param name="Simulations">The selected controller's latest simulated reads (empty when no controller is selected).</param>
public sealed record CardReadListViewModel(
    IReadOnlyList<CardReadListItemDto> Reads,
    IReadOnlyList<CardReadScpOptionDto> Scps,
    Guid? ScpId,
    int Take,
    IReadOnlyList<ControllerCommandDto> Simulations);

public static class CardReadLabels
{
    public static string ToCss(CardReadOutcome outcome) => outcome switch
    {
        CardReadOutcome.Granted => "success",
        CardReadOutcome.Denied => "danger",
        _ => "info",
    };

    public static string ToLabel(CardReadOutcome outcome) => outcome switch
    {
        CardReadOutcome.Granted => "Granted",
        CardReadOutcome.Denied => "Denied",
        _ => "Pending",
    };

    /// <summary>The raw bits in groups of 4, first bit first.</summary>
    public static string Binary(CardReadDto read)
    {
        if (read.RawBits is null || read.BitCount is not { } count)
        {
            return string.Empty;
        }

        var bits = WiegandDecoder.Bits(read.RawBits, count);
        var text = new StringBuilder(bits.Length + (bits.Length / 4));
        for (var index = 0; index < bits.Length; index++)
        {
            if (index > 0 && index % 4 == 0)
            {
                text.Append(' ');
            }

            text.Append(bits[index] ? '1' : '0');
        }

        return text.ToString();
    }

    public static string Hex(CardReadDto read) => read.RawBits is { Length: > 0 } bytes ? Convert.ToHexString(bytes) : string.Empty;
}
