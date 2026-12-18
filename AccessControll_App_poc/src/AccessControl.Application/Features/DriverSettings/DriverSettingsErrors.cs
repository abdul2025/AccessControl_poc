using AccessControl.Domain.Catalog;

namespace AccessControl.Application.Features.DriverSettings;

public static class DriverSettingsErrors
{
    public const string Validation = Domain.Entities.DriverSettings.ValidationErrorCode;
    public const string ConcurrencyConflict = "DriverSettings.ConcurrencyConflict";

    /// <summary>The Gateway cannot start: not all three commands were saved.</summary>
    public const string NotConfigured = "DriverSettings.NotConfigured";

    public const string ConcurrencyConflictMessage =
        "The driver settings were changed by someone else after you opened this form. Close it, reload the page and try again.";

    public const string HowToFix =
        "Open the Web application, page \"Gateway driver\" (/DriverSettings), fill in and save commands 11, 19 and 12, then start the Gateway again.";

    public const string NoRecordMessage =
        $"No driver settings are saved in the database (table GatewayDriverSettings is empty). {HowToFix}";

    public static string MissingCommandsMessage(IEnumerable<DriverStartCommand> missing) =>
        $"The driver settings are not complete. Not saved yet: command {string.Join(", command ", missing.Select(command => (int)command))}. {HowToFix}";

    public static string InvalidMessage(int version, string reason) =>
        $"The saved driver settings v{version} break a rule: {reason} {HowToFix}";
}
