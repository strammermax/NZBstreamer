using System.Buffers.Text;
using System.Text;

namespace NZBstreamer.Core.Yenc;

/// <summary>Kop- en staartgegevens van één yEnc-deel (=ybegin / =ypart / =yend).</summary>
public sealed record YencDeel(string Naam, int Deel, long Begin, long Einde, long TotaleGrootte, int Lengte, uint? Crc);

public sealed class YencFout(string bericht) : Exception(bericht);

/// <summary>
/// Decodeert een yEnc-artikel (body zonder NNTP-dot-stuffing) zonder extra kopieën: schrijft direct in <c>doel</c>.
/// Controleert de lengte en, als die er is, de CRC uit =yend.
/// </summary>
public static class YencDecoder
{
    public static YencDeel Decodeer(ReadOnlySpan<byte> artikel, Span<byte> doel, out int geschreven)
    {
        geschreven = 0;
        string? naam = null;
        int deel = 1;
        long totaal = 0, begin = 1, einde = 0;
        int? verwachtLengte = null;
        uint? crc = null;
        var inData = false;

        while (!artikel.IsEmpty)
        {
            var eol = artikel.IndexOf((byte)'\n');
            var regel = eol < 0 ? artikel : artikel[..eol];
            artikel = eol < 0 ? default : artikel[(eol + 1)..];
            if (!regel.IsEmpty && regel[^1] == '\r') regel = regel[..^1];

            if (regel.StartsWith("=ybegin "u8))
            {
                totaal = Getal(regel, "size="u8) ?? throw new YencFout("=ybegin zonder size");
                deel = (int)(Getal(regel, "part="u8) ?? 1);
                naam = Naam(regel);
                einde = totaal;
                inData = true;
                continue;
            }
            if (!inData) continue;
            if (regel.StartsWith("=ypart "u8))
            {
                begin = Getal(regel, "begin="u8) ?? begin;
                einde = Getal(regel, "end="u8) ?? einde;
                continue;
            }
            if (regel.StartsWith("=yend"u8))
            {
                verwachtLengte = (int?)Getal(regel, "size="u8);
                var hex = Waarde(regel, deel > 1 || einde - begin + 1 != totaal ? "pcrc32="u8 : "crc32="u8);
                if (hex.IsEmpty) hex = Waarde(regel, "pcrc32="u8);
                if (!hex.IsEmpty && Utf8Parser.TryParse(hex, out uint waarde, out _, 'X')) crc = waarde;
                inData = false;
                break;
            }

            for (var i = 0; i < regel.Length; i++)
            {
                var b = regel[i];
                if (b == '=')
                {
                    if (++i >= regel.Length) break;   // '=' aan het regeleinde: kapotte regel, rest negeren
                    b = (byte)(regel[i] - 64);
                }
                if (geschreven >= doel.Length) throw new YencFout("Doelbuffer te klein");
                doel[geschreven++] = (byte)(b - 42);
            }
        }

        if (naam is null) throw new YencFout("Geen =ybegin gevonden");
        if (inData) throw new YencFout("Geen =yend gevonden (artikel afgekapt)");
        if (verwachtLengte is { } l && l != geschreven) throw new YencFout($"Lengte {geschreven} ≠ =yend size {l}");
        if (crc is { } c && Crc32.Bereken(doel[..geschreven]) != c) throw new YencFout("CRC klopt niet");
        return new YencDeel(naam, deel, begin, einde, totaal, geschreven, crc);
    }

    private static ReadOnlySpan<byte> Waarde(ReadOnlySpan<byte> regel, ReadOnlySpan<byte> sleutel)
    {
        var p = IndexVanSleutel(regel, sleutel);
        if (p < 0) return default;
        var rest = regel[(p + sleutel.Length)..];
        var spatie = rest.IndexOf((byte)' ');
        return spatie < 0 ? rest : rest[..spatie];
    }

    private static int IndexVanSleutel(ReadOnlySpan<byte> regel, ReadOnlySpan<byte> sleutel)
    {
        // sleutel moet aan het begin van een woord staan (bijv. "size=" niet binnen "psize=")
        var start = 0;
        while (true)
        {
            var p = regel[start..].IndexOf(sleutel);
            if (p < 0) return -1;
            p += start;
            if (p == 0 || regel[p - 1] == ' ') return p;
            start = p + 1;
        }
    }

    private static long? Getal(ReadOnlySpan<byte> regel, ReadOnlySpan<byte> sleutel)
        => Utf8Parser.TryParse(Waarde(regel, sleutel), out long v, out _) ? v : null;

    private static string Naam(ReadOnlySpan<byte> regel)
    {
        var p = IndexVanSleutel(regel, "name="u8);
        return p < 0 ? "" : Encoding.UTF8.GetString(regel[(p + 5)..]).Trim();   // name= staat altijd achteraan
    }
}
