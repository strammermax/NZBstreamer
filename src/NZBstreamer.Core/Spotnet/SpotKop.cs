using System.Security.Cryptography;
using System.Text;

namespace NZBstreamer.Core.Spotnet;

/// <summary>Een spot zoals die uit de XOVER-regel (onderwerp + From) te halen is, zonder het artikel zelf te lezen.</summary>
/// <param name="Categorie">0 = beeld, 1 = geluid, 2 = spellen, 3 = applicaties.</param>
/// <param name="SubCats">Bijv. "a9", "b4", "d15", "z0" (letter = soort, getal = waarde).</param>
public sealed record SpotKop(
    string MessageId, string Titel, string Tag, string Poster, int Categorie, IReadOnlyList<string> SubCats,
    long Grootte, DateTimeOffset Datum, int KeyId, bool Geverifieerd, string? SpotterId);

/// <summary>
/// Leest een spot uit de NNTP-headers. Het From-adres heeft de vorm
/// <c>Naam &lt;[PUBKEY[.USERSIG]]@[CAT][KEYID][SUBCATS].[GROOTTE].[..].[..].[..].[HANDTEKENING]&gt;</c>.
/// Gebaseerd op Spotweb (BSD-3-Clause, zie THIRD-PARTY.md): <c>Services_Format_Parsing::parseHeader</c> en
/// <c>Services_Signing_Base::verifySpotHeader/verifyFullSpot</c>. Teksten komen binnen als Latin-1 (zoals op de draad),
/// anders klopt de handtekening niet; daarna naar UTF-8.
/// </summary>
public static class SpotKopLezer
{
    /// <summary>Publieke sleutels van de Spotnet-ondertekenservers (keyid → modulus, exponent AQAB).</summary>
    public static readonly IReadOnlyDictionary<int, string> Sleutels = new Dictionary<int, string>
    {
        [2] = "ys8WSlqonQMWT8ubG0tAA2Q07P36E+CJmb875wSR1XH7IFhEi0CCwlUzNqBFhC+P",
        [3] = "uiyChPV23eguLAJNttC/o0nAsxXgdjtvUvidV2JL+hjNzc4Tc/PPo2JdYvsqUsat",
        [4] = "1k6RNDVD6yBYWR6kHmwzmSud7JkNV4SMigBrs+jFgOK5Ldzwl17mKXJhl+su/GR9",
    };

    private const long OndertekenVerplichtVanaf = 1293870080;      // begin 2011

    /// <param name="onderwerp">Subject-header (Latin-1).</param>
    /// <param name="van">From-header (Latin-1).</param>
    /// <returns>null als het geen spot is.</returns>
    public static SpotKop? Lees(string onderwerp, string van, DateTimeOffset datum, string messageId, IReadOnlyDictionary<int, string>? sleutels = null)
    {
        sleutels ??= Sleutels;
        messageId = messageId.Trim().Trim('<', '>');
        var lt = van.IndexOf('<');
        if (lt < 1 || !van.EndsWith('>')) return null;
        var adres = van[(lt + 1)..^1];
        var at = adres.LastIndexOf('@');
        if (at < 0) return null;
        var kop = adres[(at + 1)..];
        var voor = adres[..at].Split('.');
        var eigenSleutel = voor[0];
        var gebruikersHandtekening = voor.Length > 1 ? voor[1] : null;

        var velden = kop.Split('.');
        if (velden.Length < 6 || velden[0].Length < 2 || !char.IsAsciiDigit(velden[0][0]) || !char.IsAsciiDigit(velden[0][1])) return null;
        var poster = van[..(lt - 1 >= 0 ? lt - 1 : 0)];
        var categorie = velden[0][0] - '1';
        var keyId = velden[0][1] - '0';
        _ = long.TryParse(velden[1], out var grootte);
        var subcats = SubCats(velden[0][2..]);

        var (titel, tag) = TitelEnTag(onderwerp, keyId != 1);
        if (titel.Length == 0 || poster.Length == 0) return null;

        var verplicht = keyId != 1 || datum.ToUnixTimeSeconds() > OndertekenVerplichtVanaf;
        var handtekening = velden[^1];
        bool geverifieerd;
        string? spotterId = null;
        if (!verplicht) geverifieerd = true;
        else if (handtekening.Length == 0) geverifieerd = false;
        else
        {
            var teControleren = titel + kop[..(kop.Length - handtekening.Length - 1)] + poster;
            var zelfOndertekend = keyId == 7 || (keyId == 2 && eigenSleutel.Length > 50);
            if (zelfOndertekend)
            {
                // Hashcash: SHA-1 van "<messageid>" begint met 0000; daarna handtekening met de sleutel uit de header.
                geverifieerd = Convert.ToHexStringLower(SHA1.HashData(Encoding.Latin1.GetBytes($"<{messageId}>"))).StartsWith("0000", StringComparison.Ordinal);
                var modulus = SpotFormaat.NaarBase64(eigenSleutel);
                if (geverifieerd && Veilig(() => SpotRsa.Controleer(teControleren, handtekening, modulus)))
                    spotterId = SpotterIdVan(modulus);
            }
            else geverifieerd = sleutels.TryGetValue(keyId, out var m) && Veilig(() => SpotRsa.Controleer(teControleren, handtekening, m));

            // Nieuwere spots: ook de gebruiker ondertekent "<messageid>" met de eigen sleutel → spotter-id.
            if (geverifieerd && !string.IsNullOrEmpty(gebruikersHandtekening) && eigenSleutel.Length > 0)
            {
                var modulus = SpotFormaat.NaarBase64(eigenSleutel);
                geverifieerd = Veilig(() => SpotRsa.Controleer($"<{messageId}>", gebruikersHandtekening, modulus));
                spotterId = geverifieerd ? SpotterIdVan(modulus) : null;
            }
        }

        if (datum > DateTimeOffset.UtcNow) datum = DateTimeOffset.UtcNow;
        return new SpotKop(messageId, Utf8(titel), Utf8(tag), Utf8(poster), categorie, subcats, grootte, datum, keyId, geverifieerd, spotterId);
    }

    /// <summary>"a9b4d15z0" of "a09b04d15z00" → ["a9","b4","d15","z0"]; onbekende letters overslaan.</summary>
    internal static List<string> SubCats(string lijst)
    {
        var uit = new List<string>();
        var s = lijst.ToLowerInvariant();
        for (var i = 0; i < s.Length;)
        {
            var letter = s[i++];
            var begin = i;
            while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
            if ("abcdz".Contains(letter) && i > begin && int.TryParse(s.AsSpan(begin, i - begin), out var w))
                uit.Add($"{letter}{w}");
        }
        return uit;
    }

    private static (string Titel, string Tag) TitelEnTag(string onderwerp, bool recent)
    {
        var delen = onderwerp.Split('|');
        if (recent) return (delen[0].Trim(), delen.Length > 1 ? delen[1].Trim() : "");
        if (delen.Length <= 1) return (onderwerp.Trim(), "");
        // Oud formaat: titel | ... | tag (de laatste twee velden vallen af voor de titel).
        return (string.Join('|', delen[..Math.Max(0, delen.Length - 2)]).Trim(), delen[^1].Trim());
    }

    private static string SpotterIdVan(string modulusBase64) => SpotFormaat.SpotterId(Convert.FromBase64String(modulusBase64));

    private static bool Veilig(Func<bool> f)
    {
        try { return f(); }
        catch (FormatException) { return false; }
    }

    /// <summary>Spotnet-teksten zijn UTF-8 bytes die als Latin-1 binnenkwamen; terugzetten waar dat geldig is.</summary>
    private static string Utf8(string latin1)
    {
        var bytes = Encoding.Latin1.GetBytes(latin1);
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); }
        catch (DecoderFallbackException) { return latin1; }
    }
}
