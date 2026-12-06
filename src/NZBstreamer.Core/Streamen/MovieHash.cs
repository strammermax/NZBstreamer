using System.Buffers.Binary;

namespace NZBstreamer.Core.Streamen;

/// <summary>
/// OpenSubtitles-hash van een video (5.6): bestandsgrootte + de som van de eerste en laatste 64 KB als 64-bit getallen
/// (little-endian, overloop mag). Zelfde berekening als onze Start-plugin en de OpenSubtitles-plugin van Jellyfin.
/// Leest maar 128 KB, dus ook bij streamen vanaf Usenet snel.
/// </summary>
public static class MovieHash
{
    private const int Blok = 65536;

    /// <summary>16 hextekens, of null als de stream te klein of niet doorzoekbaar is.</summary>
    public static async Task<string?> BerekenAsync(Stream s, CancellationToken ct = default)
    {
        if (!s.CanSeek || s.Length < Blok) return null;
        var lengte = s.Length;
        var buf = new byte[Blok];
        var som = unchecked((ulong)lengte);
        foreach (var begin in new[] { 0L, lengte - Blok })
        {
            s.Position = begin;
            await s.ReadExactlyAsync(buf, ct).ConfigureAwait(false);
            for (var i = 0; i < Blok; i += 8) som = unchecked(som + BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(i)));
        }
        return som.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }
}
