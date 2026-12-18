using AccessControl.Domain.Catalog;

namespace AccessControl.Infrastructure.Aero.Driver;

/// <summary>
/// The command 11 / 19 / 12 values one driver run uses (spec §5.3), as saved on the Web's Gateway driver page. Fixed
/// from <see cref="AeroDriver.Start"/> to <see cref="AeroDriver.Stop"/>: 19 can be sent only once per driver start, and
/// the IP Server channel numbers (<see cref="IpServerConnections"/>) depend on the 11 and 12 values it started with.
/// </summary>
/// <param name="Version">The saved row's version.</param>
public sealed record DriverStartSettings(DriverCommandValues Values, int Version);
