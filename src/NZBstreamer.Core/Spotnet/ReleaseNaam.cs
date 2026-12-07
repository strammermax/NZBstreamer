using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace NZBstreamer.Core.Spotnet;

/// <summary>
/// Wat uit een release- of spottitel te halen is. <see cref="Sleutel"/> groepeert versies van dezelfde film
/// (titel + jaar) of aflevering (titel + SxxEyy; seizoenspakket: titel + Sxx).
/// </summary>
public sealed record ReleaseInfo(string Titel, int? Jaar, int? Seizoen, int? Aflevering, string? Resolutie, string? Bron, string? Codec, string Sleutel)
{
    public bool IsSerie => Seizoen is not null;
}

/// <summary>Lezer voor namen als "Spider-Man.No.Way.Home.2021.2160p.WEB-DL.x265" of "Top Gear S01E02 NL subs".</summary>
public static partial class ReleaseNaam
{
    public static ReleaseInfo Lees(string naam)
    {
        var tekst = Scheiding().Replace(naam ?? "", " ").Trim();
        var einde = tekst.Length;
        int? seizoen = null, aflevering = null, jaar = null;

        if (Serie().Match(tekst) is { Success: true } s)
        {
            seizoen = int.Parse(s.Groups["s"].Value, CultureInfo.InvariantCulture);
            aflevering = s.Groups["e"].Success ? int.Parse(s.Groups["e"].Value, CultureInfo.InvariantCulture) : null;
            einde = s.Index;
        }
        if (Kenmerk().Match(tekst) is { Success: true } k && k.Index > 0 && k.Index < einde) einde = k.Index;
        // Jaar: niet aan het begin (titel "1917"); het laatste vóór de kenmerken ("Blade Runner 2049 2017").
        if (Jaar().Matches(tekst[..einde]).LastOrDefault(j => j.Index > 0) is { } gevonden)
        {
            jaar = int.Parse(gevonden.Value, CultureInfo.InvariantCulture);
            einde = gevonden.Index;
        }

        var titel = Rand().Replace(tekst[..einde], "").Trim();
        if (titel.Length == 0) titel = tekst;
        var res = Resolutie().Match(tekst) is { Success: true } r ? NaarResolutie(r.Value) : null;
        var bron = Bron().Match(tekst) is { Success: true } b ? NaarBron(b.Value) : null;
        var codec = Codec().Match(tekst) is { Success: true } c ? NaarCodec(c.Value) : null;

        var basis = Normaal(titel);
        var sleutel = seizoen is { } sz
            ? aflevering is { } af ? $"{basis}|s{sz:00}e{af:00}" : $"{basis}|s{sz:00}"
            : jaar is { } jr ? $"{basis}|{jr}" : basis;
        return new ReleaseInfo(titel, jaar, seizoen, aflevering, res, bron, codec, sleutel);
    }

    /// <summary>Kleine letters, zonder accenten en leestekens; "&amp;" = "and".</summary>
    internal static string Normaal(string titel)
    {
        // Zelf de accenten weghalen: Normalize() werkt niet als de server zonder ICU draait (InvariantGlobalization).
        var sb = new StringBuilder(titel.Length);
        foreach (var ch in titel.Replace("&", " and ").ToLowerInvariant())
        {
            if (ch is '\'' or '’') continue;
            var i = MetAccent.IndexOf(ch);
            sb.Append(i >= 0 ? ZonderAccent[i] : char.IsLetterOrDigit(ch) ? ch : ' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private const string MetAccent = "àáâãäåāèéêëēìíîïòóôõöøùúûüýÿñçß";
    private const string ZonderAccent = "aaaaaaaeeeeeiiiioooooouuuuyyncs";

    private static string NaarResolutie(string v) => v.ToLowerInvariant() switch
    {
        "4k" or "uhd" => "2160p",
        var x => x,
    };

    private static string NaarBron(string v) => v.ToLowerInvariant().Replace(" ", "-") switch
    {
        "bluray" or "blu-ray" or "bdrip" or "brrip" => "BluRay",
        "remux" => "Remux",
        "web-dl" or "webdl" => "WEB-DL",
        "webrip" or "web" => "WEB",
        "hdtv" => "HDTV",
        "dvdrip" or "dvd" => "DVD",
        _ => v,
    };

    private static string NaarCodec(string v) => v.ToLowerInvariant().Replace(" ", "").Replace(".", "") switch
    {
        "x265" or "h265" or "hevc" => "H.265",
        "x264" or "h264" or "avc" => "H.264",
        "av1" => "AV1",
        _ => v,
    };

    [GeneratedRegex(@"[._]+")] private static partial Regex Scheiding();
    [GeneratedRegex(@"\bS(?<s>\d{1,2})\s?(?:E(?<e>\d{1,3}))?\b|\b(?<s>\d{1,2})x(?<e>\d{2})\b|\b(?:seizoen|season)\s?(?<s>\d{1,2})\b(?:[\s\-,]*(?:aflevering|episode|afl|ep)\s?(?<e>\d{1,3})\b)?", RegexOptions.IgnoreCase)] private static partial Regex Serie();
    [GeneratedRegex(@"(?<=[\s(\[])(?:19[2-9]\d|20\d\d)(?=[\s)\]]|$)")] private static partial Regex Jaar();
    [GeneratedRegex(@"\b(?:\d{3,4}p|4k|uhd|bluray|blu-ray|bdrip|brrip|remux|web-?dl|webrip|web|hdtv|dvdrip|x26[45]|h\.?26[45]|hevc|hdr|nl\s?subs?|dts|ac3|aac|multi|proper|repack|complete)\b", RegexOptions.IgnoreCase)] private static partial Regex Kenmerk();
    [GeneratedRegex(@"\b(?:2160p|1080p|720p|576p|480p|4k|uhd)\b", RegexOptions.IgnoreCase)] private static partial Regex Resolutie();
    [GeneratedRegex(@"\b(?:remux|blu-?ray|bdrip|brrip|web-?dl|webrip|web|hdtv|dvdrip|dvd)\b", RegexOptions.IgnoreCase)] private static partial Regex Bron();
    [GeneratedRegex(@"\b(?:x26[45]|h\.?26[45]|hevc|avc|av1)\b", RegexOptions.IgnoreCase)] private static partial Regex Codec();
    [GeneratedRegex(@"^[\s\-–\[\](){}]+|[\s\-–\[\](){}]+$")] private static partial Regex Rand();
}
