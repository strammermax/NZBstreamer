using System.Text;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Core.Spotnet;

/// <summary>
/// Reacties op spots (groep <c>free.usenet</c>). De message-id van een reactie is <c>&lt;spotdeel.waardering.x.y[.z]@spot.net&gt;</c>
/// (nu meestal 4 delen; Spotweb kent alleen 5):
/// daaruit volgen de spot (<c>spotdeel@spot.net</c>) en de waardering (1–10, 0 = geen). Gebaseerd op Spotweb (BSD-3-Clause,
/// zie THIRD-PARTY.md): <c>Services_Retriever_Comments</c>, <c>Services_Retriever_CommentsArticleParser</c>, <c>verifyComment</c>.
/// </summary>
public static class SpotReacties
{
    public const int MaxTekst = 10 * 1024;

    /// <summary>Uit een XOVER-regel; null als het geen Spotnet-reactie is.</summary>
    public static (Reactie Reactie, string Spot)? UitOverzicht(OverzichtRegel r)
    {
        var id = r.MessageId.Trim().Trim('<', '>');
        var at = id.LastIndexOf('@');
        if (at <= 0) return null;
        var delen = id[..at].Split('.');
        if (delen.Length < 2 || delen[0].Length == 0) return null;
        var spot = delen[0] + id[at..];
        var waardering = delen.Length >= 4 && int.TryParse(delen[1], out var w) && w is >= 0 and <= 10 ? w : 0;
        var lt = r.Van.IndexOf('<');
        var poster = Utf8((lt > 0 ? r.Van[..lt] : r.Van).Trim().Trim('"'));
        return (new Reactie(id, poster, SpotSync.Datum(r.Datum), waardering, null, false, null), spot);
    }

    /// <summary>Haalt kop en tekst op en controleert de handtekening. Niet meer op de server = lege tekst.</summary>
    public static async Task<Reactie> VulAanAsync(IOverzichtBron koppen, IArtikelBron bodies, Reactie r, CancellationToken ct = default)
    {
        List<string> kop;
        byte[] body;
        try
        {
            kop = await koppen.HaalKopAsync(r.MessageId, ct).ConfigureAwait(false);
            body = await bodies.HaalBodyAsync(r.MessageId, ct).ConfigureAwait(false);
        }
        catch (ArtikelNietGevonden) { return r with { Tekst = "" }; }

        string? sig = null, modulus = null, exponent = null, van = null;
        foreach (var regel in kop)
        {
            var dp = regel.IndexOf(':');
            if (dp < 0) continue;
            var waarde = regel[(dp + 1)..].TrimStart(' ');
            switch (regel[..dp].ToLowerInvariant())
            {
                case "x-user-signature": sig = waarde.Trim(); break;
                case "x-user-key":
                    modulus = Tussen(waarde, "Modulus");
                    exponent = Tussen(waarde, "Exponent");
                    break;
                case "from": van = waarde; break;
            }
        }
        // Body zoals op de draad (Latin-1), zonder de laatste regelovergang.
        var ruw = Encoding.Latin1.GetString(body).TrimEnd('\r', '\n');
        var ok = false;
        if (sig is not null && modulus is not null)
        {
            var naam = van is null ? "" : (van.IndexOf('<') is var lt and > 0 ? van[..lt] : van).Trim();
            ok = Probeer(() => SpotRsa.Controleer($"<{r.MessageId}>", sig, modulus, exponent ?? "AQAB"))
                || Probeer(() => SpotRsa.Controleer($"<{r.MessageId}>{ruw}\r\n{naam}", sig, modulus, exponent ?? "AQAB"));
        }
        var tekst = SpotDetail.Beschrijving(Utf8(ruw));
        if (tekst.Length > MaxTekst) tekst = tekst[..MaxTekst];
        return r with
        {
            Tekst = tekst,
            Geverifieerd = ok,
            SpotterId = ok ? SpotFormaat.SpotterId(Convert.FromBase64String(modulus!)) : null,
        };
    }

    private static string? Tussen(string xml, string naam)
    {
        var a = xml.IndexOf($"<{naam}>", StringComparison.Ordinal);
        var b = xml.IndexOf($"</{naam}>", StringComparison.Ordinal);
        return a >= 0 && b > a ? xml[(a + naam.Length + 2)..b].Trim() : null;
    }

    private static bool Probeer(Func<bool> f)
    {
        try { return f(); }
        catch (FormatException) { return false; }
    }

    private static string Utf8(string latin1)
    {
        var b = Encoding.Latin1.GetBytes(latin1);
        try { return new UTF8Encoding(false, true).GetString(b); }
        catch (DecoderFallbackException) { return latin1; }
    }
}
