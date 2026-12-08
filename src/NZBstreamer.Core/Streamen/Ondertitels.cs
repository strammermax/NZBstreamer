using System.Text;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;

namespace NZBstreamer.Core.Streamen;

/// <summary>Een ondertitel uit de release. Taal = ISO 639-1 (nl, en, …) als die uit de naam blijkt.</summary>
public sealed record Ondertitel(string Bestand, string? Taal, string Label);

/// <summary>
/// Ondertitels uit de release zelf (5.6, eerste bron): losse <c>.srt</c>/<c>.vtt</c>-bestanden in de NZB. De browser
/// toont alleen WebVTT, dus SRT wordt omgezet. Online bronnen (OpenSubtitles enz.) komen via de plugin "ondertitels".
/// </summary>
public static partial class Ondertitels
{
    public const long MaxGrootte = 5 << 20;

    private static readonly Dictionary<string, (string Code, string Naam)> Talen = new(StringComparer.OrdinalIgnoreCase)
    {
        ["nl"] = ("nl", "Nederlands"), ["nld"] = ("nl", "Nederlands"), ["dut"] = ("nl", "Nederlands"), ["dutch"] = ("nl", "Nederlands"), ["nederlands"] = ("nl", "Nederlands"),
        ["en"] = ("en", "Engels"), ["eng"] = ("en", "Engels"), ["english"] = ("en", "Engels"),
        ["de"] = ("de", "Duits"), ["ger"] = ("de", "Duits"), ["deu"] = ("de", "Duits"), ["german"] = ("de", "Duits"),
        ["fr"] = ("fr", "Frans"), ["fre"] = ("fr", "Frans"), ["fra"] = ("fr", "Frans"), ["french"] = ("fr", "Frans"),
        ["es"] = ("es", "Spaans"), ["spa"] = ("es", "Spaans"), ["spanish"] = ("es", "Spaans"),
    };

    public static bool IsOndertitel(string naam) => naam.EndsWith(".srt", StringComparison.OrdinalIgnoreCase) || naam.EndsWith(".vtt", StringComparison.OrdinalIgnoreCase);

    /// <summary>Losse ondertitels in de NZB, Nederlands eerst.</summary>
    public static List<Ondertitel> Lijst(NzbDocument nzb) => nzb.Bestanden
        .Where(b => IsOndertitel(b.Bestandsnaam) && b.Segmenten.Sum(s => s.Bytes) <= MaxGrootte * 2)     // yEnc-overhead
        .Select(b => Maak(b.Bestandsnaam))
        .OrderBy(o => o.Taal == "nl" ? 0 : o.Taal is null ? 2 : 1).ThenBy(o => o.Bestand, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public static Ondertitel Maak(string bestand)
    {
        var delen = Path.GetFileNameWithoutExtension(bestand).Split(['.', '_', '-', ' '], StringSplitOptions.RemoveEmptyEntries);
        foreach (var d in delen.Reverse().Take(3))
            if (Talen.TryGetValue(d, out var t))
                return new(bestand, t.Code, delen.Any(x => x.Equals("forced", StringComparison.OrdinalIgnoreCase)) ? t.Naam + " (geforceerd)" : t.Naam);
        return new(bestand, null, Path.GetFileNameWithoutExtension(bestand));
    }

    /// <summary>Haalt een ondertitel uit de NZB en geeft WebVTT. Null = niet gevonden of te groot.</summary>
    public static async Task<string?> AlsVttAsync(NzbDocument nzb, string bestand, IArtikelBron bron, CancellationToken ct = default)
    {
        var b = nzb.Bestanden.FirstOrDefault(x => x.Bestandsnaam == bestand && IsOndertitel(x.Bestandsnaam));
        if (b is null) return null;
        await using var s = await NzbStream.OpenAsync(b, bron, ct: ct).ConfigureAwait(false);
        if (s.Length > MaxGrootte) return null;
        using var ms = new MemoryStream();
        await s.CopyToAsync(ms, ct).ConfigureAwait(false);
        return NaarVtt(Tekst(ms.ToArray()));
    }

    /// <summary>Leest een veilig geselecteerd lokaal bestand uit een afgeronde download als WebVTT.</summary>
    public static async Task<string?> AlsVttUitBestandAsync(string pad, CancellationToken ct = default)
    {
        var info = new FileInfo(pad);
        if (!IsOndertitel(info.Name) || !info.Exists || info.Length > MaxGrootte) return null;
        var bytes = await File.ReadAllBytesAsync(pad, ct).ConfigureAwait(false);
        return NaarVtt(Tekst(bytes));
    }

    /// <summary>UTF-8 (met of zonder BOM, ook UTF-16 met BOM); anders Latin-1 (oude Nederlandse SRT's).</summary>
    internal static string Tekst(byte[] b)
    {
        if (b is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..]) return new StreamReader(new MemoryStream(b), detectEncodingFromByteOrderMarks: true).ReadToEnd();
        var start = b is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0;
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(b, start, b.Length - start); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(b); }
    }

    /// <summary>SRT (of al VTT) → WebVTT: kop, komma's in tijden → punten, nette regeleinden.</summary>
    public static string NaarVtt(string tekst)
    {
        tekst = tekst.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('﻿');
        if (tekst.StartsWith("WEBVTT", StringComparison.Ordinal)) return tekst;
        var sb = new StringBuilder("WEBVTT\n\n");
        sb.Append(SrtTijd().Replace(tekst.Trim(), m => $"{m.Groups[1].Value}.{m.Groups[2].Value} --> {m.Groups[3].Value}.{m.Groups[4].Value}"));
        sb.Append('\n');
        return sb.ToString();
    }

    [GeneratedRegex(@"(\d{1,2}:\d{2}:\d{2})[,.](\d{3})\s*-->\s*(\d{1,2}:\d{2}:\d{2})[,.](\d{3})")]
    private static partial Regex SrtTijd();
}
