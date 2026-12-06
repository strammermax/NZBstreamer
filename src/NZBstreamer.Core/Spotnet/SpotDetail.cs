using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Core.Spotnet;

/// <param name="Afbeelding">Message-id's van de afbeelding (nieuw formaat); <see cref="AfbeeldingUrl"/> bij oude spots.</param>
public sealed record SpotVolledig(
    string MessageId, string Titel, string Beschrijving, string Tag, string Poster, string? Website, int Categorie,
    IReadOnlyList<string> SubCats, long Grootte, string? Bestandsnaam, IReadOnlyList<string> Nzb,
    IReadOnlyList<string> Afbeelding, string? AfbeeldingUrl, int? AfbeeldingBreedte, int? AfbeeldingHoogte,
    bool Geverifieerd, string? SpotterId, DateTimeOffset Datum);

/// <summary>
/// Volledige spot: XML uit de <c>X-XML</c>-headers, handtekening uit <c>X-User-Signature</c>/<c>X-User-Key</c>,
/// NZB en afbeelding uit losse artikelen. Gebaseerd op Spotweb (BSD-3-Clause, zie THIRD-PARTY.md):
/// <c>Services_Nntp_SpotReader::readFullSpot/readBinary</c> en <c>Services_Format_Parsing::parseFull</c>.
/// </summary>
public static partial class SpotDetail
{
    public const int MaxXml = 50 * 1024;          // grotere spots zijn spam (zoals Spotweb)

    public static async Task<SpotVolledig?> LeesAsync(IOverzichtBron bron, string messageId, CancellationToken ct = default)
    {
        var id = messageId.Trim().Trim('<', '>');
        return Lees(id, await bron.HaalKopAsync(id, ct).ConfigureAwait(false));
    }

    /// <summary>Uit de headerregels (Latin-1, zoals HEAD ze geeft).</summary>
    public static SpotVolledig? Lees(string messageId, IReadOnlyList<string> kop)
    {
        var xml = new StringBuilder();
        string? userSig = null, xmlSig = null, modulus = null, exponent = null, datum = null;
        foreach (var r in kop)
        {
            var dp = r.IndexOf(':');
            if (dp < 0) continue;
            var naam = r[..dp].ToLowerInvariant();
            var waarde = r[(dp + 1)..].TrimStart(' ');
            switch (naam)
            {
                case "x-xml": xml.Append(waarde); break;
                case "x-user-signature": userSig = waarde.Trim(); break;
                case "x-xml-signature": xmlSig = waarde.Trim(); break;
                case "date": datum = waarde; break;
                case "x-user-key":
                    modulus = Element(waarde, "Modulus");
                    exponent = Element(waarde, "Exponent");
                    break;
            }
        }
        if (xml.Length == 0 || xml.Length > MaxXml) return null;

        // Handtekening: gebruiker tekent "<messageid>" (of de XML-handtekening).
        var geverifieerd = false;
        if (userSig is not null && modulus is not null)
        {
            geverifieerd = Probeer(() => SpotRsa.Controleer($"<{messageId}>", userSig, modulus, exponent ?? "AQAB"))
                || (xmlSig is not null && Probeer(() => SpotRsa.Controleer(xmlSig, userSig, modulus, exponent ?? "AQAB")));
        }
        var spotterId = geverifieerd ? SpotFormaat.SpotterId(Convert.FromBase64String(modulus!)) : null;

        var p = ParseXml(Utf8(xml.ToString()));
        if (p is null) return null;
        var posting = p.Element("Posting") ?? p;
        string T(string n) => (string?)posting.Element(n) ?? "";
        var key = int.TryParse(T("Key"), out var k) ? k : 0;
        var cat = int.TryParse(T("Category").Trim(), out var c) ? c : 0;
        var catEl = posting.Element("Category");
        var subs = (catEl?.Elements("Sub") ?? []).Concat(catEl?.Elements("SubCat") ?? []).Select(e => (string)e)
            .SelectMany(s => Subcat().Matches(s).Select(m => $"{char.ToLowerInvariant(m.Groups[2].Value[0])}{int.Parse(m.Groups[3].Value)}"))
            .Distinct().ToList();
        // In de XML staat de categorie met tekst ervoor ("1"+subs); alleen het getal telt.
        var catTekst = catEl?.Nodes().OfType<XText>().FirstOrDefault()?.Value.Trim();
        if (int.TryParse(catTekst, out var c2)) cat = c2;
        if (key != 1) cat -= 1;

        var img = posting.Element("Image");
        var imgSegs = img?.Elements("Segment").Select(e => ((string)e).Trim()).Where(GeldigId).ToList() ?? [];
        _ = DateTimeOffset.TryParse(datum ?? "", out var d);
        if (long.TryParse(T("Created"), out var created) && created > 0) d = DateTimeOffset.FromUnixTimeSeconds(created);

        return new SpotVolledig(
            messageId,
            System.Net.WebUtility.HtmlDecode(T("Title")).Trim(),
            Beschrijving(T("Description")),
            T("Tag").Trim(), T("Poster").Trim(),
            T("Website").Trim() is { Length: > 0 } w && w.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? w : null,
            cat, subs, long.TryParse(T("Size"), out var g) ? g : 0, T("Filename") is { Length: > 0 } f ? f : null,
            posting.Element("NZB")?.Elements("Segment").Select(e => ((string)e).Trim()).Where(GeldigId).ToList() ?? [],
            imgSegs, imgSegs.Count == 0 && img is not null && ((string)img).Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase) ? ((string)img).Trim() : null,
            int.TryParse((string?)img?.Attribute("Width"), out var bw) ? bw : null,
            int.TryParse((string?)img?.Attribute("Height"), out var bh) ? bh : null,
            geverifieerd, spotterId, d);
    }

    /// <summary>NZB of afbeelding uit artikelen: regels aan elkaar, Spotnet-codering eraf, NZB daarna raw deflate.</summary>
    public static async Task<byte[]> LeesBinairAsync(IArtikelBron bron, IReadOnlyList<string> segmenten, bool gecomprimeerd, int max = 32 * 1024 * 1024, CancellationToken ct = default)
    {
        using var ruw = new MemoryStream();
        foreach (var s in segmenten)
        {
            var body = await bron.HaalBodyAsync(s, ct).ConfigureAwait(false);
            foreach (var b in body) if (b != '\r' && b != '\n') ruw.WriteByte(b);
            if (ruw.Length > max) throw new InvalidDataException("Bijlage van de spot is te groot.");
        }
        var bytes = Ontsnap(ruw.GetBuffer().AsSpan(0, (int)ruw.Length));
        if (!gecomprimeerd) return bytes;
        using var uit = new MemoryStream();
        using (var z = new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress))
        {
            var buf = new byte[81920];
            int n;
            while ((n = await z.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
            {
                uit.Write(buf, 0, n);
                if (uit.Length > max) throw new InvalidDataException("NZB van de spot is te groot.");
            }
        }
        return uit.ToArray();
    }

    /// <summary>=A \0, =B \r, =C \n, =D = op bytes.</summary>
    internal static byte[] Ontsnap(ReadOnlySpan<byte> s)
    {
        var uit = new byte[s.Length];
        var j = 0;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '=' && i + 1 < s.Length && s[i + 1] is (byte)'A' or (byte)'B' or (byte)'C' or (byte)'D')
            {
                uit[j++] = s[++i] switch { (byte)'A' => 0, (byte)'B' => (byte)'\r', (byte)'C' => (byte)'\n', _ => (byte)'=' };
            }
            else uit[j++] = s[i];
        }
        return uit[..j];
    }

    /// <summary>Spotnet-beschrijving: [br] en &lt;br&gt; worden regels, HTML-entiteiten en tags weg. Platte tekst; de client toont het als tekst.</summary>
    internal static string Beschrijving(string ruw)
    {
        var t = Br().Replace(ruw, "\n");
        t = Tags().Replace(t, "");
        t = System.Net.WebUtility.HtmlDecode(t);
        return t.Replace("\r", "").Trim();
    }

    /// <summary>Herstelt bekende fouten van Spotnet-clients: stuurtekens weg, CDATA om vrije tekstvelden.</summary>
    internal static XElement? ParseXml(string xml)
    {
        xml = Stuur().Replace(xml, "");
        xml = xml.Replace("spot.net></Segment>", "spot.net</Segment>").Replace("spot.ne</Segment>", "spot.net</Segment>");
        foreach (var e in new[] { "Title", "Description", "Image", "Tag", "Website" })
        {
            var open = $"<{e}>";
            var i = xml.IndexOf(open, StringComparison.OrdinalIgnoreCase);
            var j = xml.IndexOf($"</{e}>", StringComparison.OrdinalIgnoreCase);
            if (i < 0 || j < i) continue;
            var inhoud = xml.Substring(i + open.Length, j - i - open.Length);
            if (!inhoud.StartsWith("<![CDATA[", StringComparison.Ordinal) && !inhoud.Contains("<Segment", StringComparison.OrdinalIgnoreCase))
                xml = xml[..(i + open.Length)] + "<![CDATA[" + inhoud.Replace("]]>", "]]]]><![CDATA[>") + "]]>" + xml[j..];
        }
        try
        {
            using var r = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxXml * 4 });
            return XElement.Load(r);
        }
        catch (XmlException) { return null; }
    }

    private static string? Element(string xml, string naam)
    {
        var m = Regex.Match(xml, $"<{naam}>([^<]*)</{naam}>");
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }

    private static bool GeldigId(string id) => id.Length > 0 && id.AsSpan().IndexOfAny("<> \r\n") < 0 && id.Contains('@');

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

    [GeneratedRegex(@"(\d+)([aAbBcCdDzZ])(\d+)")] private static partial Regex Subcat();
    [GeneratedRegex(@"\[br\]|<br\s*/?>", RegexOptions.IgnoreCase)] private static partial Regex Br();
    [GeneratedRegex(@"\[/?[a-z]+(=[^\]]*)?\]|<[^>]+>", RegexOptions.IgnoreCase)] private static partial Regex Tags();
    [GeneratedRegex(@"[\x00-\x08\x0B\x0C\x0E-\x1F]")] private static partial Regex Stuur();
}
