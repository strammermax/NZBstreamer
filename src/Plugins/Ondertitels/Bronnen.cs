using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace NZBstreamer.Plugins.Ondertitels;

/// <summary>Eén online bron. Ids beginnen met <see cref="Voorvoegsel"/> zodat ophalen bij de juiste bron uitkomt.</summary>
public interface IBron
{
    string Code { get; }
    string Voorvoegsel { get; }
    bool Ingesteld { get; }
    Task<List<Gevonden>> ZoekAsync(Zoekvraag v, IReadOnlyList<string> talen, CancellationToken ct = default);
    Task<string?> HaalAsync(string id, CancellationToken ct = default);
}

/// <summary>
/// Meerdere bronnen op volgorde van voorkeur. Resultaten samengevoegd: taal, hash, release, bronvolgorde, niet voor
/// slechthorenden, downloads. Een bron die faalt, wordt overgeslagen; falen ze allemaal, dan komt de eerste fout terug.
/// </summary>
public sealed class Zoeker(IReadOnlyList<IBron> bronnen)
{
    public async Task<List<Gevonden>> ZoekAsync(Zoekvraag v, IReadOnlyList<string> talen, IReadOnlyList<string> volgorde, CancellationToken ct = default)
    {
        var actief = bronnen.Where(b => b.Ingesteld).OrderBy(b => Plek(volgorde, b.Code)).ToList();
        if (actief.Count == 0) throw new BronFout("Vul eerst een API-sleutel in bij de plugininstellingen.", 503);
        var taken = actief.Select(async (b, i) =>
        {
            try { return (Prio: i, Lijst: await b.ZoekAsync(v, talen, ct).ConfigureAwait(false), Fout: (BronFout?)null); }
            catch (BronFout e) { return (Prio: i, Lijst: new List<Gevonden>(), Fout: e); }
            catch (Exception e) when (e is HttpRequestException or JsonException || (e is TaskCanceledException && !ct.IsCancellationRequested))
            { return (Prio: i, Lijst: new List<Gevonden>(), Fout: new BronFout($"{b.Code} is niet bereikbaar.")); }
        }).ToList();
        var uit = await Task.WhenAll(taken).ConfigureAwait(false);
        if (uit.All(u => u.Fout is not null)) throw uit[0].Fout!;
        return uit.SelectMany(u => u.Lijst.Select(g => (u.Prio, g)))
            .OrderBy(x => Plek(talen, x.g.Taal)).ThenByDescending(x => x.g.HashKlopt).ThenByDescending(x => x.g.Score)
            .ThenBy(x => x.Prio).ThenBy(x => x.g.Slechthorend).ThenByDescending(x => x.g.Downloads)
            .Select(x => x.g).Take(50).ToList();
    }

    public async Task<string?> HaalAsync(string id, CancellationToken ct = default) =>
        bronnen.FirstOrDefault(b => id.StartsWith(b.Voorvoegsel, StringComparison.Ordinal)) is { } b ? await b.HaalAsync(id, ct).ConfigureAwait(false) : null;

    internal static int Plek(IReadOnlyList<string> lijst, string waarde)
    {
        for (var i = 0; i < lijst.Count; i++) if (string.Equals(lijst[i], waarde, StringComparison.OrdinalIgnoreCase)) return i;
        return lijst.Count;
    }
}

/// <summary>Gedeeld: zoekcache (12 uur), ondertitelcache en SRT uit een ZIP.</summary>
public static partial class BronHulp
{
    private const int Max = 5 << 20;

    public static async Task<List<Gevonden>> GecachedAsync(string cacheMap, string sleutel, TimeProvider tijd, Func<Task<List<Gevonden>>> zoek, CancellationToken ct)
    {
        var pad = Path.Combine(cacheMap, "zoek", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sleutel)))[..32] + ".json");
        if (File.Exists(pad) && tijd.GetUtcNow() - File.GetLastWriteTimeUtc(pad) < TimeSpan.FromHours(12))
            try { return JsonSerializer.Deserialize(await File.ReadAllTextAsync(pad, ct).ConfigureAwait(false), OndertitelJson.Default.ListGevonden) ?? []; }
            catch (JsonException) { }
        var lijst = await zoek().ConfigureAwait(false);
        Directory.CreateDirectory(Path.GetDirectoryName(pad)!);
        await File.WriteAllTextAsync(pad, JsonSerializer.Serialize(lijst, OndertitelJson.Default.ListGevonden), ct).ConfigureAwait(false);
        return lijst;
    }

    /// <summary>Haalt het bestand op (SRT of ZIP), maakt er WebVTT van en bewaart dat.</summary>
    public static async Task<string?> BestandAsync(HttpClient http, string cacheMap, string id, HttpRequestMessage vraag, int? seizoen, int? aflevering, CancellationToken ct)
    {
        var pad = Path.Combine(cacheMap, "bestanden", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..32] + ".vtt");
        if (File.Exists(pad)) return await File.ReadAllTextAsync(pad, ct).ConfigureAwait(false);
        using var r = await http.SendAsync(vraag, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode) throw Fout((int)r.StatusCode);
        if (r.Content.Headers.ContentLength > Max) throw new BronFout("Ondertitel is te groot.");
        var bytes = await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        if (bytes.Length > Max) throw new BronFout("Ondertitel is te groot.");
        if (bytes is [(byte)'P', (byte)'K', ..])
        {
            if (UitZip(bytes, seizoen, aflevering) is not { } srt) return null;
            bytes = srt;
        }
        var vtt = Vtt.Van(bytes);
        Directory.CreateDirectory(Path.GetDirectoryName(pad)!);
        await File.WriteAllTextAsync(pad, vtt, ct).ConfigureAwait(false);
        return vtt;
    }

    public static BronFout Fout(int status) => status switch
    {
        401 or 403 => new BronFout("De bron weigert de API-sleutel."),
        429 => new BronFout("De limiet van de bron is bereikt; probeer het later.", 429),
        _ => new BronFout($"De bron gaf fout {status}."),
    };

    /// <summary>Grootste SRT uit de ZIP; bij een serie alleen die van de gevraagde aflevering (of de enige zonder nummer).</summary>
    public static byte[]? UitZip(byte[] data, int? seizoen, int? aflevering)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
            var srt = zip.Entries.Where(e => e.FullName.EndsWith(".srt", StringComparison.OrdinalIgnoreCase) && e.Length <= Max)
                .OrderByDescending(e => e.Length).ToList();
            if (seizoen is { } s && aflevering is { } a)
            {
                var passend = srt.Where(e => Aflevering().Match(e.Name) is { Success: true } m && int.Parse(m.Groups[1].Value) == s && int.Parse(m.Groups[2].Value) == a).ToList();
                srt = passend.Count > 0 ? passend : srt.Count == 1 && !Aflevering().IsMatch(srt[0].Name) ? srt : [];
            }
            if (srt.Count == 0) return null;
            using var stroom = srt[0].Open();
            var buf = new byte[Max + 1];
            var n = stroom.ReadAtLeast(buf, buf.Length, throwOnEndOfStream: false);
            return n > Max ? null : buf[..n];
        }
        catch (InvalidDataException) { return null; }
    }

    [GeneratedRegex(@"S(\d{1,2})E(\d{1,3})(?![\dE])", RegexOptions.IgnoreCase)]
    private static partial Regex Aflevering();
}

/// <summary>
/// Subdl. Zoeken kan alleen met een TMDB- of IMDb-id (bij series ook seizoen en aflevering). De API wil de sleutel in
/// de URL: die URL wordt nergens gelogd en de cachesleutel bevat hem niet.
/// </summary>
public sealed class Subdl(HttpClient http, string cacheMap, Func<string?> sleutel, TimeProvider? tijd = null) : IBron
{
    public string Code => "subdl";
    public string Voorvoegsel => "sd:";
    public bool Ingesteld => !string.IsNullOrEmpty(sleutel());

    public async Task<List<Gevonden>> ZoekAsync(Zoekvraag v, IReadOnlyList<string> talen, CancellationToken ct = default)
    {
        var serie = v.Seizoen is not null;
        if (!Ingesteld || (v.TmdbId is null && v.ImdbId is null) || (serie && (v.TmdbId is null || v.Aflevering is null))) return [];
        var p = "languages=" + Uri.EscapeDataString(string.Join(',', talen.Select(t => t.ToUpperInvariant()))) + "&subs_per_page=30&type=" + (serie ? "tv" : "movie")
            + (v.TmdbId is { } t ? "&tmdb_id=" + t : "&imdb_id=" + Uri.EscapeDataString(v.ImdbId!))
            + (serie ? $"&season_number={v.Seizoen}&episode_number={v.Aflevering}" : "");
        return await BronHulp.GecachedAsync(cacheMap, "subdl|" + p + "|" + v.Release, tijd ?? TimeProvider.System, async () =>
        {
            using var r = await http.GetAsync("https://api.subdl.com/api/v1/subtitles?api_key=" + Uri.EscapeDataString(sleutel()!) + "&" + p, ct).ConfigureAwait(false);
            if (!r.IsSuccessStatusCode) throw BronHulp.Fout((int)r.StatusCode);
            var antwoord = JsonSerializer.Deserialize(await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false), OndertitelJson.Default.SubdlAntwoord);
            return (antwoord?.Subtitles ?? []).Where(s => GeldigPad(s.Url)).Select(s => new Gevonden(
                $"sd:{v.Seizoen}:{v.Aflevering}:{Convert.ToBase64String(Encoding.UTF8.GetBytes(s.Url!)).Replace('+', '-').Replace('/', '_').TrimEnd('=')}",
                (s.Language ?? s.Lang ?? "?").ToLowerInvariant(), s.ReleaseName ?? "", 0, "Subdl", false, s.Hi == true, ReleaseScore.Van(s.ReleaseName ?? "", v.Release))).ToList();
        }, ct).ConfigureAwait(false);
    }

    public async Task<string?> HaalAsync(string id, CancellationToken ct = default)
    {
        var d = id.Split(':');
        if (d.Length != 4) return null;
        string url;
        try { var b = d[3].Replace('-', '+').Replace('_', '/'); url = Encoding.UTF8.GetString(Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '='))); }
        catch (FormatException) { return null; }
        if (!GeldigPad(url)) return null;
        using var vraag = new HttpRequestMessage(HttpMethod.Get, "https://dl.subdl.com" + url);
        return await BronHulp.BestandAsync(http, cacheMap, id, vraag, Getal(d[1]), Getal(d[2]), ct).ConfigureAwait(false);
    }

    /// <summary>Alleen een pad op de downloadserver; geen ander adres en geen "..".</summary>
    private static bool GeldigPad(string? url) => url is not null && url.StartsWith("/subtitle/", StringComparison.Ordinal) && !url.Contains("..") && url.All(c => char.IsAsciiLetterOrDigit(c) || "/-_.".Contains(c));
    internal static int? Getal(string s) => int.TryParse(s, out var n) ? n : null;
}

/// <summary>SubSource: eerst de film/serie zoeken (precies één treffer), dan de ondertitels per taal. Sleutel in de kop.</summary>
public sealed partial class SubSource(HttpClient http, string cacheMap, Func<string?> sleutel, TimeProvider? tijd = null) : IBron
{
    private const string Basis = "https://api.subsource.net/api/v1/";
    private static readonly Dictionary<string, string> Talen = new() { ["nl"] = "dutch", ["en"] = "english", ["de"] = "german", ["fr"] = "french", ["es"] = "spanish" };

    public string Code => "subsource";
    public string Voorvoegsel => "ss:";
    public bool Ingesteld => !string.IsNullOrEmpty(sleutel());

    public async Task<List<Gevonden>> ZoekAsync(Zoekvraag v, IReadOnlyList<string> talen, CancellationToken ct = default)
    {
        var serie = v.Seizoen is not null;
        if (!Ingesteld || (serie && v.Aflevering is null)) return [];
        var cache = $"subsource|{v.Titel}|{v.Jaar}|{v.ImdbId}|{v.Seizoen}|{v.Aflevering}|{string.Join(',', talen)}|{v.Release}";
        return await BronHulp.GecachedAsync(cacheMap, cache, tijd ?? TimeProvider.System, async () =>
        {
            var seizoen = serie ? "&season=" + v.Seizoen : "";
            List<SsFilm> films = [];
            var imdb = v.ImdbId is { } i ? Cijfers().Match(i).Value : "";
            if (imdb.Length > 0) films = (await Vraag("movies/search?searchType=imdb&imdb=tt" + imdb + seizoen, ct).ConfigureAwait(false)).Films();
            if (films.Count == 0 && v.Titel.Length > 0)
                films = (await Vraag("movies/search?searchType=text&q=" + Uri.EscapeDataString(v.Titel) + seizoen, ct).ConfigureAwait(false)).Films()
                    .Where(f => (Kaal(f.Title) == Kaal(v.Titel) || Kaal(f.AlternateTitle) == Kaal(v.Titel)) && (v.Jaar is null || f.ReleaseYear?.ToString() == v.Jaar.ToString())).ToList();
            var ids = films.Select(f => f.MovieId).Where(x => x > 0).Distinct().ToList();
            if (ids.Count != 1) return [];           // twijfel: liever niets dan de ondertitel van een andere film
            var uit = new List<Gevonden>();
            foreach (var taal in talen.Where(Talen.ContainsKey))
            {
                var pad = $"subtitles?movieId={ids[0]}&language={Talen[taal]}&limit=50" + (serie ? $"&seasonNumber={v.Seizoen}&episodeNumber={v.Aflevering}" : "");
                foreach (var s in (await Vraag(pad, ct).ConfigureAwait(false)).Ondertitels())
                {
                    if (s.SubtitleId <= 0 || s.ForeignParts == true || !string.Equals(s.Language, Talen[taal], StringComparison.OrdinalIgnoreCase)) continue;
                    var naam = Namen(s.ReleaseInfo).OrderByDescending(n => ReleaseScore.Van(n, v.Release)).FirstOrDefault() ?? "";
                    uit.Add(new Gevonden($"ss:{s.SubtitleId}:{v.Seizoen}:{v.Aflevering}", taal, naam, 0, "SubSource", false, s.HearingImpaired == true, ReleaseScore.Van(naam, v.Release)));
                }
            }
            return uit;
        }, ct).ConfigureAwait(false);
    }

    public async Task<string?> HaalAsync(string id, CancellationToken ct = default)
    {
        var d = id.Split(':');
        if (d.Length != 4 || !long.TryParse(d[1], out var nr) || nr <= 0) return null;
        if (!Ingesteld) throw new BronFout("Vul eerst de SubSource API-sleutel in.", 503);
        using var vraag = Maak($"subtitles/{nr}/download");
        return await BronHulp.BestandAsync(http, cacheMap, id, vraag, Subdl.Getal(d[2]), Subdl.Getal(d[3]), ct).ConfigureAwait(false);
    }

    private HttpRequestMessage Maak(string pad)
    {
        var v = new HttpRequestMessage(HttpMethod.Get, Basis + pad);
        v.Headers.TryAddWithoutValidation("X-API-Key", sleutel());
        v.Headers.TryAddWithoutValidation("User-Agent", "NZBstreamer v0.1");
        return v;
    }

    private async Task<SsAntwoord> Vraag(string pad, CancellationToken ct)
    {
        using var vraag = Maak(pad);
        using var r = await http.SendAsync(vraag, ct).ConfigureAwait(false);
        if (!r.IsSuccessStatusCode) throw BronHulp.Fout((int)r.StatusCode);
        var a = JsonSerializer.Deserialize(await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false), OndertitelJson.Default.SsAntwoord);
        return a is { Success: not false, Data.ValueKind: JsonValueKind.Array } ? a : throw new BronFout("SubSource gaf een onverwacht antwoord.");
    }

    private static IEnumerable<string> Namen(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => [e.GetString()!],
        JsonValueKind.Array => e.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!),
        _ => [],
    };

    private static string Kaal(string? s) => Rest().Replace((s ?? "").ToLowerInvariant(), " ").Trim();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Cijfers();
    [GeneratedRegex(@"[\W_]+")]
    private static partial Regex Rest();
}

internal sealed record SubdlAntwoord([property: JsonPropertyName("subtitles")] List<SubdlItem>? Subtitles);
internal sealed record SubdlItem(
    [property: JsonPropertyName("url")] string? Url,
    [property: JsonPropertyName("release_name")] string? ReleaseName,
    [property: JsonPropertyName("language")] string? Language,
    [property: JsonPropertyName("lang")] string? Lang,
    [property: JsonPropertyName("hi")] bool? Hi);

internal sealed record SsAntwoord([property: JsonPropertyName("success")] bool? Success, [property: JsonPropertyName("data")] JsonElement Data)
{
    public List<SsFilm> Films() => Data.Deserialize(OndertitelJson.Default.ListSsFilm) ?? [];
    public List<SsOndertitel> Ondertitels() => Data.Deserialize(OndertitelJson.Default.ListSsOndertitel) ?? [];
}
internal sealed record SsFilm(
    [property: JsonPropertyName("movieId")] long MovieId,
    [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("alternateTitle")] string? AlternateTitle,
    [property: JsonPropertyName("releaseYear")] int? ReleaseYear);
internal sealed record SsOndertitel(
    [property: JsonPropertyName("subtitleId")] long SubtitleId,
    [property: JsonPropertyName("language")] string? Language,
    [property: JsonPropertyName("releaseInfo")] JsonElement ReleaseInfo,
    [property: JsonPropertyName("hearingImpaired")] bool? HearingImpaired,
    [property: JsonPropertyName("foreignParts")] bool? ForeignParts);
