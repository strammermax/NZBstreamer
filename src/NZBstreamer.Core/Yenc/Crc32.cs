namespace NZBstreamer.Core.Yenc;

/// <summary>CRC-32 (IEEE), zoals yEnc hem gebruikt (pcrc32 / crc32).</summary>
public static class Crc32
{
    private static readonly uint[] Tabel = MaakTabel();

    private static uint[] MaakTabel()
    {
        var tabel = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            tabel[i] = c;
        }
        return tabel;
    }

    public static uint Bereken(ReadOnlySpan<byte> data, uint vorige = 0)
    {
        var crc = ~vorige;
        foreach (var b in data) crc = Tabel[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }
}
