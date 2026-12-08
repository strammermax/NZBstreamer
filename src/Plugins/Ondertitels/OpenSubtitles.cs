using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace NZBstreamer.Plugins.Ondertitels;

/// <summary>Wat er gezocht wordt (uit de releasenaam of TMDB).</summary>
public sealed record Zoekvraag(string Titel, int? Jaar = null, int? Seizoen = null, int? Aflevering = null, string? ImdbId = null,
    int? TmdbId = null, string? Release = null, string? MovieHash = null, int? TvdbId = null);

/// <summary>Een gevonden ondertitel. Id = "os:&lt;file_id&gt;".</summary>
public sealed record Gevonden(string Id, string Taal, string Naam, int Downloads, string Bron, bool HashKlopt = false, bool Slechthorend = false, int Score = 0);

/// <summary>Bron gaf een fout (sleutel ongeldig, limiet bereikt, …); de melding is voor de gebruiker.</summary>
public sealed class BronFout(string melding, int status = 502) : Exception(melding) { public int Status { get; } = status; }

/// <summary>
/// OpenSubtitles (REST v1). Zoeken: <c>GET /subtitles</c>; ophalen: <c>POST /download</c> geeft een tijdelijke link.
/// Zoekresultaten (ook "niets gevonden") 12 uur in de cache; opgehaalde ondertitels blijvend (als WebVTT).
/// De API-sleutel gaat alleen in de kop <c>Api-Key</c> en wordt nooit gelogd of bewaard.
/// </summary>
public sealed partial class OpenSubtitles(HttpClient http, string cacheMap, Func<string?> sleutel, TimeProvider? tijd = null) : IBron
{
    public const string Basis = "https://api.opensubtitles.com/api/v1/";
    private static readonly TimeSpan Bewaren = TimeSpan.FromHours(12);
    private TimeProvider Tijd => tijd ?? TimeProvider.System;
    public string Code => "opensubtitles";
    public string Voorvoegsel => "os:";
    public bool Ingesteld => !string.IsNullOrEmpty(sleutel());

    public async Task<List<Gevonden>> ZoekAsync(Zoekvraag v, IReadOnlyList<string> talen, CancellationToken ct = default)
    {
        // Zoals onze Start-plugin en de OpenSubtitles-plugin van Jellyfin: type, moviehash, en het beste id dat er is
        // (TMDB, dan IMDb), anders de titel. Parameters gesorteerd en in kleine letters, anders volgt een omleiding.
        var serie = v.Seizoen is not null;
        var query = new List<string> { "languages=" + string.Join(',', talen.Order(StringComparer.Ordinal)), "type=" + (serie ? "episode" : "movie") };
        if (v.MovieHash is { Length: 16 } hash && hash.All(char.IsAsciiHexDigit)) query.Add("moviehash=" + hash.ToLowerInvariant());
        if (v.TmdbId is { } tmdb) query.Add((serie ? "parent_tmdb_id=" : "tmdb_id=") + tmdb);
        else if (v.ImdbId is { } imdb && ImdbCijfers().Match(imdb) is { Success: true } m) query.Add((serie ? "parent_imdb_id=" : "imdb_id=") + m.Value.TrimStart('0'));
        else
        {
            query.Add("query=" + Uri.EscapeDataString(v.Titel.Trim().ToLowerInvariant()));
            if (v.Jaar is { } j && !serie) query.Add($"year={j}");
        }
        if (v.Seizoen is { } s) query.Add($"season_number={s}");
        if (v.Aflevering is { } a) query.Add($"episode_number={a}");
        query.Sort(StringComparer.Ordinal);
        var pad = "subtitles?" + string.Join('&', query);

        var cache = Path.Combine(cacheMap, "zoek", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(pad)))[..32] + ".json");
        if (File.Exists(cache) && Tijd.GetUtcNow() - File.GetLastWriteTimeUtc(cache) < Bewaren)
            try { return JsonSerializer.Deserialize(await File.ReadAllTextAsync(cache, ct).ConfigureAwait(false), OndertitelJson.Default.ListGevonden) ?? []; }
            catch (JsonException) { }

        using var vraag = Maak(HttpMethod.Get, pad);
        using var r = await http.SendAsync(vraag, ct).ConfigureAwait(false);
        await Controleer(r, ct).ConfigureAwait(false);
        var antwoord = await r.Content.ReadFromJsonAsync(OndertitelJson.Default.OsZoek, ct).ConfigureAwait(false);
        // Volgorde (zoals Start): taal van voorkeur; hash klopt (zelfde bestand = zelfde timing); best passende release;
        // liever niet voor slechthorenden; meest gedownload. "Alleen buitenlandse delen" (forced) valt af.
        var lijst = (antwoord?.Data ?? [])
            .Where(d => d.Attributes is { ForeignPartsOnly: not true })
            .SelectMany(d => (d.Attributes!.Files ?? []).Take(1).Select(f =>
            {
                var a = d.Attributes;
                var naam = a.Release ?? f.FileName ?? "";
                return new Gevonden("os:" + f.FileId, (a.Language ?? "?").ToLowerInvariant(), naam, a.DownloadCount, "OpenSubtitles",
                    a.MoviehashMatch == true, a.HearingImpaired == true, ReleaseScore.Van(naam, v.Release));
            }))
            .OrderBy(g => Volgorde(talen, g.Taal)).ThenByDescending(g => g.HashKlopt).ThenByDescending(g => g.Score)
            .ThenBy(g => g.Slechthorend).ThenByDescending(g => g.Downloads)
            .Take(50).ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
        await File.WriteAllTextAsync(cache, JsonSerializer.Serialize(lijst, OndertitelJson.Default.ListGevonden), ct).ConfigureAwait(false);
        return lijst;
    }

    /// <summary>Ondertitel als WebVTT (uit de cache, of ophalen via de downloadlink).</summary>
    public async Task<string?> HaalAsync(string id, CancellationToken ct = default)
    {
        if (!id.StartsWith("os:", StringComparison.Ordinal) || !long.TryParse(id.AsSpan(3), out var fileId) || fileId <= 0) return null;
        var cache = Path.Combine(cacheMap, "bestanden", $"os-{fileId}.vtt");
        if (File.Exists(cache)) return await File.ReadAllTextAsync(cache, ct).ConfigureAwait(false);

        using var vraag = Maak(HttpMethod.Post, "download");
        vraag.Content = JsonContent.Create(new OsDownloadVraag(fileId, "srt"), OndertitelJson.Default.OsDownloadVraag);
        using var r = await http.SendAsync(vraag, ct).ConfigureAwait(false);
        await Controleer(r, ct).ConfigureAwait(false);
        var link = (await r.Content.ReadFromJsonAsync(OndertitelJson.Default.OsDownload, ct).ConfigureAwait(false))?.Link;
        if (link is null || !Uri.TryCreate(link, UriKind.Absolute, out var adres) || adres.Scheme != Uri.UriSchemeHttps) throw new BronFout("OpenSubtitles gaf geen geldige downloadlink.");
        using var bestand = await http.GetAsync(adres, ct).ConfigureAwait(false);
        bestand.EnsureSuccessStatusCode();
        var bytes = await bestand.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        if (bytes.Length > 5 << 20) throw new BronFout("Ondertitel is te groot.");
        var vtt = Vtt.Van(bytes);
        Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
        await File.WriteAllTextAsync(cache, vtt, ct).ConfigureAwait(false);
        return vtt;
    }

    private HttpRequestMessage Maak(HttpMethod methode, string pad)
    {
        if (sleutel() is not { Length: > 0 } s) throw new BronFout("Vul eerst de OpenSubtitles API-sleutel in bij de plugininstellingen.", 503);
        var v = new HttpRequestMessage(methode, new Uri(new Uri(Basis), pad));
        v.Headers.TryAddWithoutValidation("Api-Key", s);
        v.Headers.TryAddWithoutValidation("User-Agent", "NZBstreamer v0.1");
        v.Headers.TryAddWithoutValidation("Accept", "application/json");
        return v;
    }

    private static async Task Controleer(HttpResponseMessage r, CancellationToken ct)
    {
        if (r.IsSuccessStatusCode) return;
        _ = await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        throw (int)r.StatusCode switch
        {
            401 or 403 => new BronFout("OpenSubtitles weigert de API-sleutel."),
            406 or 429 => new BronFout("De daglimiet van OpenSubtitles is bereikt; probeer het later.", 429),
            _ => new BronFout($"OpenSubtitles gaf fout {(int)r.StatusCode}."),
        };
    }

    private static int Volgorde(IReadOnlyList<string> talen, string taal)
    {
        for (var i = 0; i < talen.Count; i++) if (string.Equals(talen[i], taal, StringComparison.OrdinalIgnoreCase)) return i;
        return talen.Count;
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex ImdbCijfers();
}

/// <summary>
/// Hoe goed past een ondertitel bij de release die je kijkt (zelfde release = zelfde timing): gedeelde woorden, +5 als
/// de releasegroep (laatste woord) erin staat. Overgenomen uit onze Start-plugin "ondertitels".
/// </summary>
public static partial class ReleaseScore
{
    public static int Van(string ondertitel, string? release)
    {
        if (string.IsNullOrWhiteSpace(release)) return 0;
        var o = Woorden(ondertitel);
        var r = Woorden(release);
        if (o.Count == 0 || r.Count == 0) return 0;
        var score = o.Intersect(r).Count();
        var groep = Scheiding().Split(release.Trim()).LastOrDefault(w => w.Length > 0);
        if (groep is not null && o.Contains(groep.ToLowerInvariant())) score += 5;
        return score;
    }

    private static HashSet<string> Woorden(string t) => [.. Scheiding().Split(t.ToLowerInvariant()).Where(w => w.Length > 0)];

    [GeneratedRegex("[^A-Za-z0-9]+")]
    private static partial Regex Scheiding();
}

/// <summary>SRT → WebVTT (UTF-8 of Latin-1).</summary>
public static partial class Vtt
{
    public static string Van(byte[] b)
    {
        string tekst;
        var start = b is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0;
        try { tekst = new UTF8Encoding(false, true).GetString(b, start, b.Length - start); }
        catch (DecoderFallbackException) { tekst = Encoding.Latin1.GetString(b); }
        tekst = tekst.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('﻿');
        if (tekst.StartsWith("WEBVTT", StringComparison.Ordinal)) return tekst;
        return "WEBVTT\n\n" + Tijd().Replace(tekst.Trim(), m => $"{m.Groups[1].Value}.{m.Groups[2].Value} --> {m.Groups[3].Value}.{m.Groups[4].Value}") + "\n";
    }

    [GeneratedRegex(@"(\d{1,2}:\d{2}:\d{2})[,.](\d{3})\s*-->\s*(\d{1,2}:\d{2}:\d{2})[,.](\d{3})")]
    private static partial Regex Tijd();
}

internal sealed record OsZoek([property: JsonPropertyName("data")] List<OsItem>? Data);
internal sealed record OsItem([property: JsonPropertyName("attributes")] OsAttributen? Attributes);
internal sealed record OsAttributen(
    [property: JsonPropertyName("language")] string? Language,
    [property: JsonPropertyName("release")] string? Release,
    [property: JsonPropertyName("download_count")] int DownloadCount,
    [property: JsonPropertyName("hearing_impaired")] bool? HearingImpaired,
    [property: JsonPropertyName("foreign_parts_only")] bool? ForeignPartsOnly,
    [property: JsonPropertyName("moviehash_match")] bool? MoviehashMatch,
    [property: JsonPropertyName("files")] List<OsBestand>? Files);
internal sealed record OsBestand([property: JsonPropertyName("file_id")] long FileId, [property: JsonPropertyName("file_name")] string? FileName);
internal sealed record OsDownloadVraag([property: JsonPropertyName("file_id")] long FileId, [property: JsonPropertyName("sub_format")] string SubFormat);
internal sealed record OsDownload([property: JsonPropertyName("link")] string? Link);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(OsZoek))]
[JsonSerializable(typeof(OsDownloadVraag))]
[JsonSerializable(typeof(OsDownload))]
[JsonSerializable(typeof(List<Gevonden>))]
[JsonSerializable(typeof(SubdlAntwoord))]
[JsonSerializable(typeof(SsAntwoord))]
[JsonSerializable(typeof(List<SsFilm>))]
[JsonSerializable(typeof(List<SsOndertitel>))]
[JsonSerializable(typeof(List<BazarrMedia>))]
[JsonSerializable(typeof(List<BazarrCue>))]
internal sealed partial class OndertitelJson : JsonSerializerContext;
