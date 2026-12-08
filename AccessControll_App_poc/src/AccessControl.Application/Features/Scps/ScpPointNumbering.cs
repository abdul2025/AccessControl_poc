using AccessControl.Application.Features.Scps.DTOs;
using AccessControl.Domain.Catalog;

namespace AccessControl.Application.Features.Scps;

/// <summary>
/// Monitor point (113) and control point (114) numbers: a point's position among all inputs / relays of the controller,
/// boards in SIO-number order (docs/plans/step-4-sdk-commands.md §6.3). One rule for the Gateway's compiler, which gives
/// the numbers, and the activity log, which turns a transaction's source number back into the board point.
/// </summary>
public static class ScpPointNumbering
{
    /// <summary>First point number of each SIO, for the point kind <paramref name="count"/> selects.</summary>
    public static Dictionary<short, int> Offsets(IEnumerable<SnapshotSio> sios, Func<SioModelSpec, int> count)
    {
        var offsets = new Dictionary<short, int>();
        var next = 0;
        foreach (var sio in sios.OrderBy(sio => sio.Number))
        {
            offsets[sio.Number] = next;
            next += count(HardwareCatalog.For(sio.Model));
        }

        return offsets;
    }

    /// <summary>The input a monitor point number stands for in <paramref name="snapshot"/>, if any.</summary>
    public static (SnapshotSio Sio, SnapshotInput? Input, short Number)? Input(ScpConfigurationSnapshot snapshot, int monitorPointNumber) =>
        Find(snapshot, monitorPointNumber, model => model.Inputs) is { } found
            ? (found.Sio, found.Sio.Inputs.FirstOrDefault(input => input.Number == found.Number), found.Number)
            : null;

    /// <summary>The relay a control point number stands for in <paramref name="snapshot"/>, if any.</summary>
    public static (SnapshotSio Sio, SnapshotOutput? Output, short Number)? Output(ScpConfigurationSnapshot snapshot, int controlPointNumber) =>
        Find(snapshot, controlPointNumber, model => model.Outputs) is { } found
            ? (found.Sio, found.Sio.Outputs.FirstOrDefault(output => output.Number == found.Number), found.Number)
            : null;

    private static (SnapshotSio Sio, short Number)? Find(ScpConfigurationSnapshot snapshot, int pointNumber, Func<SioModelSpec, int> count)
    {
        if (pointNumber < 0)
        {
            return null;
        }

        var offset = 0;
        foreach (var sio in snapshot.Sios.OrderBy(sio => sio.Number))
        {
            var points = count(HardwareCatalog.For(sio.Model));
            if (pointNumber < offset + points)
            {
                return (sio, (short)(pointNumber - offset));
            }

            offset += points;
        }

        return null;
    }
}
