using System.Buffers.Binary;
using System.Globalization;

namespace AccessControl.Infrastructure.Aero.Provisioning;

/// <summary>
/// The config marker the Gateway keeps in the controller's Remote Memory Storage (SDK §5.14; spec §3.7 rule 3): which
/// published version the controller fully holds. The controller does not interpret it; 1852 writes it, 1851 reads it back.
/// </summary>
/// <remarks>
/// Layout (40 bytes at offset 0 of a 64-byte area): "ACP" + layout version 1, the version number (int32 little endian),
/// the 32-byte SHA-256 command hash of that version. Anything else read back — no area allocated, another tool's data —
/// is "no marker", which leads to a full download.
/// </remarks>
public sealed record ConfigMarker(int Version, string CommandHash)
{
    /// <summary>Bytes allocated with 1852 (one 1851 read block).</summary>
    public const int AreaSize = 64;

    public const int Length = 40;

    private static ReadOnlySpan<byte> Signature => "ACP\u0001"u8;

    private const int HashLength = 32;

    public byte[] ToBytes()
    {
        var bytes = new byte[Length];
        Signature.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), Version);
        Convert.FromHexString(CommandHash).CopyTo(bytes.AsSpan(8, HashLength));
        return bytes;
    }

    /// <summary>The marker in <paramref name="data"/> (read from offset <paramref name="offset"/>), or null.</summary>
    public static ConfigMarker? TryRead(int offset, ReadOnlySpan<byte> data)
    {
        if (offset != 0 || data.Length < Length || !data[..4].SequenceEqual(Signature))
        {
            return null;
        }

        var version = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4, 4));
        return version > 0 ? new ConfigMarker(version, Convert.ToHexString(data.Slice(8, HashLength))) : null;
    }

    /// <summary>Equal version and command hash (the hash is compared without regard to hex case).</summary>
    public bool Matches(int version, string commandHash) =>
        Version == version && string.Equals(CommandHash, commandHash, StringComparison.OrdinalIgnoreCase);

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"v{Version} {CommandHash[..Math.Min(12, CommandHash.Length)]}…");
}
