using System.Globalization;

namespace AccessControl.Application.Features.Scps;

/// <summary>
/// The generated name of an access point: the codes from the organization down to the location it leads to, e.g.
/// "SANS-HQ-B1-IN" and "SANS-HQ-B1-2-IN" for the second one (spec §3.8). Worked out when shown, so it follows a
/// changed location code.
/// </summary>
public static class AccessPointCodes
{
    /// <summary>The name without its direction.</summary>
    /// <param name="locationCodes">From the site down to the location the access point leads to.</param>
    public static string Format(string organizationCode, IEnumerable<string> locationCodes, short order)
    {
        var parts = locationCodes.Prepend(organizationCode);
        return string.Join('-', order > 1 ? parts.Append(Text(order)) : parts);
    }

    public static string Entry(string code) => $"{code}-IN";

    public static string Exit(string code) => $"{code}-OUT";

    /// <summary>
    /// The lowest free number into a location. A number that is also the code of a location directly inside is skipped:
    /// door 2 of B1 would otherwise read like the first door of a room "2" in B1.
    /// </summary>
    public static short NextOrder(IEnumerable<short> usedOrders, IEnumerable<string> codesInside)
    {
        var used = usedOrders.ToHashSet();
        var codes = codesInside.ToHashSet(StringComparer.OrdinalIgnoreCase);
        short order = 1;
        while (used.Contains(order) || (order > 1 && codes.Contains(Text(order))))
        {
            order++;
        }

        return order;
    }

    /// <summary>The access point number a location code reads like ("2"), or <c>null</c>. Number 1 is never shown.</summary>
    public static short? OrderLike(string locationCode) =>
        short.TryParse(locationCode, NumberStyles.None, CultureInfo.InvariantCulture, out var order)
            && order > 1
            && Text(order) == locationCode
            ? order
            : null;

    private static string Text(short order) => order.ToString(CultureInfo.InvariantCulture);
}
