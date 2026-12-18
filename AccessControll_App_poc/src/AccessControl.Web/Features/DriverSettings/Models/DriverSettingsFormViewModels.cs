using System.ComponentModel.DataAnnotations;
using AccessControl.Application.Features.DriverSettings.DTOs;
using AccessControl.Domain.Catalog;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AccessControl.Web.Features.DriverSettings.Models;

/// <summary>A structure field the user cannot change, with the value that is sent and why it is fixed.</summary>
/// <param name="Position">Field number in the SDK's field table.</param>
public sealed record DriverFixedField(string Name, string Position, string Value, string Reason);

/// <summary>
/// Base of the three command forms. Each form shows every field of the command's HID structure in the SDK's order;
/// the fixed ones (<see cref="DriverFixedField"/>) are display only and never posted.
/// </summary>
public abstract class DriverCommandFormViewModel
{
    /// <summary>Base64 row version of the saved row when the form opened; empty while no row existed.</summary>
    public string? RowVersion { get; set; }

    /// <summary>What is saved now. Not bound and not validated: non-nullable, it would count as an implicit [Required] field.</summary>
    [BindNever]
    [ValidateNever]
    public DriverSettingsDto Settings { get; set; } = null!;
}

/// <summary>Command 11 — System Level Specification (<c>CC_SYS</c>).</summary>
public sealed class SystemFormViewModel : DriverCommandFormViewModel
{
    [Range(DriverCommandValues.MinLimit, DriverCommandValues.MaxLimit)]
    [Display(Name = "nPorts")]
    public int MaxChannels { get; set; }

    [Range(DriverCommandValues.MinLimit, DriverCommandValues.MaxLimit)]
    [Display(Name = "nScps")]
    public int MaxControllers { get; set; }

    public DriverSystemDto ToDto() => new(MaxChannels, MaxControllers);

    public static SystemFormViewModel From(DriverCommandValues values) => new()
    {
        MaxChannels = values.MaxChannels,
        MaxControllers = values.MaxControllers,
    };
}

/// <summary>Command 19 — Set IP Client ID Assignment (<c>CC_IP_CLIENT_ID_ASSIGN</c>).</summary>
public sealed class IdAssignmentFormViewModel : DriverCommandFormViewModel
{
    /// <summary><c>assignmentFlags</c> bit 0.</summary>
    public bool Decrement { get; set; }

    /// <summary><c>assignmentFlags</c> bit 1.</summary>
    public bool NoReuse { get; set; }

    [Range(DriverCommandValues.MinIpClientId, DriverCommandValues.MaxIpClientId)]
    [Display(Name = "lowScpID")]
    public int IpClientIdRangeLow { get; set; }

    [Range(DriverCommandValues.MinIpClientId, DriverCommandValues.MaxIpClientId)]
    [Display(Name = "highScpID")]
    public int IpClientIdRangeHigh { get; set; }

    public DriverIdAssignmentDto ToDto() => new(
        (Decrement ? DriverCommandValues.FlagDecrement : 0) | (NoReuse ? DriverCommandValues.FlagNoReuse : 0),
        IpClientIdRangeLow,
        IpClientIdRangeHigh);

    public static IdAssignmentFormViewModel From(DriverCommandValues values) => new()
    {
        Decrement = (values.AssignmentFlags & DriverCommandValues.FlagDecrement) != 0,
        NoReuse = (values.AssignmentFlags & DriverCommandValues.FlagNoReuse) != 0,
        IpClientIdRangeLow = values.IpClientIdRangeLow,
        IpClientIdRangeHigh = values.IpClientIdRangeHigh,
    };
}

/// <summary>Command 12 — Create Channel (<c>CC_CHANNEL</c>): the IP Client listener, and what the IP Server channels use.</summary>
public sealed class ChannelFormViewModel : DriverCommandFormViewModel
{
    [Range(DriverCommandValues.MinChannelId, DriverCommandValues.MaxChannelId)]
    [Display(Name = "nChannelId")]
    public int ChannelId { get; set; }

    [Display(Name = "cType")]
    public int ChannelType { get; set; }

    [Range(DriverCommandValues.MinPort, DriverCommandValues.MaxPort)]
    [Display(Name = "cPort")]
    public int Port { get; set; }

    [Range(DriverCommandValues.MinReplyTimeoutMilliseconds, DriverCommandValues.MaxReplyTimeoutMilliseconds)]
    [Display(Name = "timer1")]
    public int ReplyTimeoutMilliseconds { get; set; }

    [Range(DriverCommandValues.MinRetryIntervalMilliseconds, DriverCommandValues.MaxRetryIntervalMilliseconds)]
    [Display(Name = "timer2")]
    public int RetryIntervalMilliseconds { get; set; }

    [Display(Name = "cType (IP Server)")]
    public int IpServerChannelType { get; set; }

    public DriverChannelDto ToDto() =>
        new(ChannelId, ChannelType, Port, ReplyTimeoutMilliseconds, RetryIntervalMilliseconds, IpServerChannelType);

    public static ChannelFormViewModel From(DriverCommandValues values) => new()
    {
        ChannelId = values.ChannelId,
        ChannelType = values.ChannelType,
        Port = values.Port,
        ReplyTimeoutMilliseconds = values.ReplyTimeoutMilliseconds,
        RetryIntervalMilliseconds = values.RetryIntervalMilliseconds,
        IpServerChannelType = values.IpServerChannelType,
    };

    public static IEnumerable<SelectListItem> Options(IEnumerable<(int Value, string Label)> types) =>
        types.Select(type => new SelectListItem($"{type.Value} — {type.Label}", type.Value.ToString()));
}
