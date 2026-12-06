using System.Text;

namespace NZBstreamer.Core.Rar;

internal static class Rar4Naam
{
    public static string Decodeer(ReadOnlySpan<byte> veld)
    {
        var scheiding = veld.IndexOf((byte)0);
        if (scheiding < 0)
            return RarHeaders.DecodeerUtf8(veld);

        var basis = veld[..scheiding];
        var unicode = veld[(scheiding + 1)..];
        if (unicode.Length < 2)
            throw OngeldigeNaam();

        var hoog = unicode[0] << 8;
        var positie = 1;
        var naam = new StringBuilder(basis.Length);
        while (positie < unicode.Length)
        {
            var vlaggen = unicode[positie++];
            for (var bits = 6; bits >= 0 && positie < unicode.Length; bits -= 2)
            {
                var teken = unicode[positie++];
                switch ((vlaggen >> bits) & 3)
                {
                    case 0:
                        naam.Append((char)teken);
                        break;
                    case 1:
                        naam.Append((char)(hoog | teken));
                        break;
                    case 2:
                        if (positie == unicode.Length) throw OngeldigeNaam();
                        naam.Append((char)((unicode[positie++] << 8) | teken));
                        break;
                    case 3:
                        var aantal = (teken & 0x7f) + 2;
                        if (aantal > basis.Length - naam.Length)
                            throw OngeldigeNaam();
                        var gecorrigeerd = (teken & 0x80) != 0;
                        if (gecorrigeerd && positie == unicode.Length) throw OngeldigeNaam();
                        var correctie = gecorrigeerd ? unicode[positie++] : 0;
                        for (var i = 0; i < aantal; i++)
                        {
                            var laag = (basis[naam.Length] + correctie) & 0xff;
                            naam.Append((char)(laag | (gecorrigeerd ? hoog : 0)));
                        }
                        break;
                }
            }
        }
        return naam.ToString();
    }

    private static InvalidDataException OngeldigeNaam() => new("De Unicode-bestandsnaam in de RAR4-header is afgekapt of ongeldig.");
}
