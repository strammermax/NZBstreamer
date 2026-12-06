using System.Net;
using System.Text.RegularExpressions;

namespace NZBstreamer.Core.Rar;

/// <summary>
/// Verzamelt mogelijke wachtwoorden: eerst wat de gebruiker opgaf, dan de NZB-metadata, dan wat in een
/// beschrijving staat ("wachtwoord: x", "password = x", "ww: x"). Teksten als "geen" of "none" tellen niet.
/// </summary>
public static partial class WachtwoordKandidaten
{
    public const int Maximum = 10;

    private static readonly HashSet<string> GeenWachtwoord = new(StringComparer.OrdinalIgnoreCase)
        { "geen", "none", "zonder", "niet", "nee", "no", "n.v.t", "n.v.t.", "nvt", "-", "is", "voor", "the", "nodig", "needed" };

    public static IReadOnlyList<string> Maak(params IEnumerable<string?>[] bronnen) => MaakTot(Maximum, bronnen);

    /// <summary>Eerste <paramref name="max"/> unieke, niet-lege kandidaten uit de bronnen, in volgorde.</summary>
    public static IReadOnlyList<string> MaakTot(int max, params IEnumerable<string?>[] bronnen)
    {
        var uit = new List<string>();
        foreach (var bron in bronnen)
            foreach (var k in bron)
                if (!string.IsNullOrWhiteSpace(k) && k.Length <= 128 && !uit.Contains(k.Trim()) && uit.Count < max)
                    uit.Add(k.Trim());
        return uit;
    }

    /// <summary>Wachtwoorden die in een (spot)beschrijving genoemd worden. HTML en BB-code worden eerst weggehaald.</summary>
    public static IEnumerable<string> UitTekst(string? tekst)
    {
        if (string.IsNullOrWhiteSpace(tekst)) yield break;
        var schoon = WebUtility.HtmlDecode(Tags().Replace(Regels().Replace(tekst, "\n"), " "));
        foreach (Match m in Patroon().Matches(schoon))
        {
            var w = m.Groups["w"].Value.Trim().Trim('"', '\'', '“', '”', '‘', '’').TrimEnd('.', ',', ';', '!', ')');
            if (w.Length == 0 || GeenWachtwoord.Contains(w) || w.Contains('=') && w.Contains(':')) continue;   // geen x264-instellingen
            yield return w;
        }
    }

    [GeneratedRegex(@"<br\s*/?>|\[br\]", RegexOptions.IgnoreCase)]
    private static partial Regex Regels();

    [GeneratedRegex(@"<[^>]*>|\[/?[a-z]+(?:=[^\]]*)?\]", RegexOptions.IgnoreCase)]
    private static partial Regex Tags();

    [GeneratedRegex(@"\b(?:wachtwoord|paswoord|password|passwd|pass|pwd|pw|ww)\b\s*(?:is\s*)?[:=\-]\s*(?<w>[^\s<]{1,64})", RegexOptions.IgnoreCase)]
    private static partial Regex Patroon();
}
