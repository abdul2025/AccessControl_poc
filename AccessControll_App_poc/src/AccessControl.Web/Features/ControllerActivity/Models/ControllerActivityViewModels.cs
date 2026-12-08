using System.Globalization;
using System.Text.Json;
using AccessControl.Application.Features.ControllerActivity;
using AccessControl.Application.Features.ControllerActivity.DTOs;
using AccessControl.Domain.Enums.ControllerActivity;

namespace AccessControl.Web.Features.ControllerActivity.Models;

/// <summary>The two tabs of the Activity page.</summary>
public static class ActivityTabs
{
    public const string Transactions = "transactions";
    public const string Messages = "messages";

    public static string Normalize(string? tab) => tab == Messages ? Messages : Transactions;
}

/// <summary>
/// The Activity page's query string. <see cref="From"/> / <see cref="To"/> come from <c>datetime-local</c> inputs and are
/// read as UTC, like every time on these pages.
/// </summary>
public sealed class ActivityQueryViewModel
{
    public string? Tab { get; set; }
    public Guid? ScpId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public short? Type { get; set; }
    public DriverMessageKind? Kind { get; set; }
    public TransactionSourceGroup? Source { get; set; }
    public bool Problems { get; set; }
    public bool Status { get; set; }
    public int Page { get; set; } = 1;

    public string CurrentTab => ActivityTabs.Normalize(Tab);

    public ControllerActivityFilterDto ToFilter() => new(
        ScpId,
        From is { } from ? new DateTimeOffset(DateTime.SpecifyKind(from, DateTimeKind.Utc)) : null,
        To is { } to ? new DateTimeOffset(DateTime.SpecifyKind(to, DateTimeKind.Utc)) : null,
        CurrentTab == ActivityTabs.Transactions ? Type : null,
        CurrentTab == ActivityTabs.Messages && Kind is { } kind && Enum.IsDefined(kind) ? kind : null,
        ProblemsOnly: CurrentTab == ActivityTabs.Messages && Problems,
        IncludeStatusReplies: CurrentTab == ActivityTabs.Messages && Status,
        Page: Math.Max(Page, 1),
        SourceGroup: CurrentTab == ActivityTabs.Transactions && Source is { } source && Enum.IsDefined(source) ? source : null);

    /// <summary>Route values of this query on another tab or page (filters kept).</summary>
    public Dictionary<string, string> RouteValues(string? tab = null, int? page = null)
    {
        var values = new Dictionary<string, string> { ["tab"] = tab ?? CurrentTab };
        if (ScpId is { } scpId)
        {
            values["scpId"] = scpId.ToString();
        }

        if (From is { } from)
        {
            values["from"] = from.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        }

        if (To is { } to)
        {
            values["to"] = to.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        }

        if ((tab ?? CurrentTab) == CurrentTab)
        {
            if (Type is { } type)
            {
                values["type"] = type.ToString(CultureInfo.InvariantCulture);
            }

            if (Kind is { } kind)
            {
                values["kind"] = kind.ToString();
            }

            if (Source is { } source)
            {
                values["source"] = source.ToString();
            }

            if (Problems)
            {
                values["problems"] = "true";
            }

            if (Status)
            {
                values["status"] = "true";
            }
        }

        values["page"] = (page ?? 1).ToString(CultureInfo.InvariantCulture);
        return values;
    }
}

/// <param name="Transactions">Set on the Transactions tab.</param>
/// <param name="Messages">Set on the Driver &amp; controller messages tab.</param>
public sealed record ControllerActivityViewModel(
    ActivityQueryViewModel Query,
    IReadOnlyList<ControllerActivityScpOptionDto> Scps,
    IReadOnlyList<TransactionTypeOptionDto> TransactionTypes,
    ControllerActivityPageDto<ControllerTransactionListItemDto>? Transactions,
    ControllerActivityPageDto<DriverMessageListItemDto>? Messages)
{
    public bool IsTransactionsTab => Query.CurrentTab == ActivityTabs.Transactions;

    /// <summary>Only the first page follows new rows: refreshing a later page would shift what the user is reading.</summary>
    public bool LiveRefresh => Query.Page <= 1;

    public int Page => IsTransactionsTab ? Transactions?.Page ?? 1 : Messages?.Page ?? 1;

    public bool HasMore => IsTransactionsTab ? Transactions?.HasMore == true : Messages?.HasMore == true;
}

/// <summary>Display text and CSS hooks for activity rows (views never ToString() an enum).</summary>
public static class ActivityLabels
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static readonly IReadOnlyList<DriverMessageKind> Kinds = Enum.GetValues<DriverMessageKind>();

    public static readonly IReadOnlyList<TransactionSourceGroup> SourceGroups = Enum.GetValues<TransactionSourceGroup>();

    public static string ToLabel(TransactionSourceGroup group) => group switch
    {
        TransactionSourceGroup.Controller => "Controller",
        TransactionSourceGroup.Boards => "I/O boards (communication, tamper, power)",
        TransactionSourceGroup.Inputs => "Inputs (monitor points)",
        TransactionSourceGroup.Relays => "Relays (control points)",
        TransactionSourceGroup.AccessPoints => "Access points (cards, door, exit buttons, reader tamper)",
        _ => "Other (time zones, procedures, triggers…)",
    };

    public static string ToLabel(DriverMessageKind kind) => kind switch
    {
        DriverMessageKind.Connection => "Connection",
        DriverMessageKind.IdReport => "ID report",
        DriverMessageKind.Provisioning => "Acceptance",
        DriverMessageKind.CommandStatus => "Command status",
        DriverMessageKind.Nak => "NAK",
        DriverMessageKind.CommandUnanswered => "No answer",
        DriverMessageKind.TransactionLogStatus => "Transaction log",
        DriverMessageKind.TransactionGap => "Serial gap",
        DriverMessageKind.StatusReply => "Status reply",
        DriverMessageKind.MemoryData => "Memory / structures",
        DriverMessageKind.DriverLifecycle => "Driver",
        _ => "Other reply",
    };

    public static string ToCss(DriverMessageDto message) => message.IsProblem
        ? "danger"
        : message.Kind switch
        {
            DriverMessageKind.Connection or DriverMessageKind.Provisioning or DriverMessageKind.DriverLifecycle => "info",
            DriverMessageKind.CommandStatus => "success",
            _ => "neutral",
        };

    /// <summary>Badge colour of a change-of-state meaning: alarm / fault / disconnected red, secure green, the rest grey.</summary>
    public static string MeaningCss(short code, short sourceType) => sourceType == TransactionSources.ControlPoint
        ? code == 4 ? "active" : "neutral"
        : code switch
        {
            1 or 2 or 4 or 5 => "danger",
            3 => "success",
            _ => "warning",
        };

    /// <summary>"[7:1]" — HID's notation for transaction type and code (SDK §11.10).</summary>
    public static string Code(ControllerTransactionDto transaction) =>
        string.Create(CultureInfo.InvariantCulture, $"[{transaction.TransactionType}:{transaction.TransactionCode}]");

    /// <summary>"tranTypeCoSDoor" → "CoSDoor": the wrapper's type name without its prefix.</summary>
    public static string TypeName(short type, string? name) =>
        name is { Length: > 8 } && name.StartsWith("tranType", StringComparison.Ordinal)
            ? name["tranType".Length..]
            : name ?? string.Create(CultureInfo.InvariantCulture, $"Type {type}");

    public static string Controller(string? scpName, short? scpNumber, int? driverScpNumber) =>
        scpName is not null
            ? string.Create(CultureInfo.InvariantCulture, $"SCP {scpNumber} · {scpName}")
            : driverScpNumber is { } driver
                ? string.Create(CultureInfo.InvariantCulture, $"Driver SCP {driver} (not linked)")
                : "Gateway";

    public static string Time(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>Stored JSON, indented for reading; shown as stored when it is not valid JSON.</summary>
    public static string Pretty(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(document.RootElement, Indented);
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
