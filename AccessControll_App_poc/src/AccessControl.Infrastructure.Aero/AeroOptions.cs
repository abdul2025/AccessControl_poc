using System.ComponentModel.DataAnnotations;

namespace AccessControl.Infrastructure.Aero;

/// <summary>
/// Technical options of the Gateway host (configuration section <c>Aero</c>). None of them is a field of a driver
/// command: the values of 11 / 19 / 12 come only from the database (spec §5.3, <see cref="Driver.DriverStartSettings"/>).
/// </summary>
public sealed class AeroOptions
{
    public const string SectionName = "Aero";

    /// <summary>Optional driver debug log file; empty disables it.</summary>
    public string? DebugFilePath { get; set; }

    /// <summary>Seconds to wait for a command status reply before a posted command is reported as unanswered.</summary>
    [Range(5, 300)]
    public int CommandStatusTimeoutSeconds { get; set; } = 30;
}
