using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NZBstreamer.Plugins.Ondertitels;

/// <summary>Optionele Bazarr-bron. Paden blijven op de server; de browser krijgt alleen een willekeurige id.</summary>
public sealed class Bazarr(HttpClient http, string cacheMap, Func<string?> adres, Func<string?> sleutel, Func<bool> aan) : IBron
{
    private const int MaxAntwoord = 5 << 20;
    private readonly ConcurrentDictionary<string, string> paden = new(StringComparer.Ordinal);
    public string Code => "bazarr";
    public string Voorvoegsel => "bz:";
    public bool Ingesteld => aan() && GeldigAdres() is not null && !string.IsNullOrWhiteSpace(sleutel());

    public async Task<List<Gevonden>> ZoekAsync(Zoekvraag v, IReadOnlyList<string> talen, CancellationToken ct = default)
    {
        if (!Ingesteld || (v.TmdbId is null && string.IsNullOrWhiteSpace(v.ImdbId) && v.TvdbId is null && string.IsNullOrWhiteSpace(v.Titel))) return [];
        var uri = GeldigAdres()!;
        var serieZoeken = v.Seizoen is not null;
        var type = serieZoeken ? "series" : "movies";
        BazarrMedia? item;
        if (serieZoeken && v.Seizoen is { } seizoen && v.Aflevering is { } aflevering)
        {
            var serie = await ZoekMediaAsync(uri, type, v, ct).ConfigureAwait(false);
            if (serie?.SonarrSeriesId is not { } seriesId) return [];
            var episodes = await BazarrApi.LeesAsync(http,
                Vraag(uri, "api/episodes?seriesid%5B%5D=" + seriesId.ToString(System.Globalization.CultureInfo.InvariantCulture)), sleutel()!, ct).ConfigureAwait(false);
            item = episodes.Lijst(OndertitelJson.Default.ListBazarrMedia).FirstOrDefault(e => e.Seizoen == seizoen && e.Aflevering == aflevering);
        }
        else item = await ZoekMediaAsync(uri, type, v, ct).ConfigureAwait(false);

        if (item?.Ondertitels is not { Count: > 0 } subs) return [];
        var gevraagdeTalen = talen.Select(Taalcode).Where(x => x.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var uit = new List<Gevonden>();
        foreach (var sub in subs)
        {
            var taal = Taalcode(sub.Code2);
            if (sub.Forced == true || !gevraagdeTalen.Contains(taal) || sub.Pad is not { Length: > 0 } pad || !pad.EndsWith(".srt", StringComparison.OrdinalIgnoreCase)) continue;
            var id = Guid.NewGuid().ToString("N");
            paden[id] = pad;
            if (paden.Count > 4096)
                foreach (var oud in paden.Keys.Take(512)) paden.TryRemove(oud, out _);
            var naam = pad.Replace('\\', '/').Split('/').Last();
            uit.Add(new Gevonden("bz:" + id, taal, naam, 0, "Bazarr", Slechthorend: sub.Hi == true));
        }
        return uit;
    }

    private async Task<BazarrMedia?> ZoekMediaAsync(Uri uri, string type, Zoekvraag v, CancellationToken ct)
    {
        const int pageSize = 200;
        for (var start = 0; start < 50_000; start += pageSize)
        {
            var pad = $"api/{type}?start={start}&length={pageSize}";
            var antwoord = await BazarrApi.LeesAsync(http, Vraag(uri, pad), sleutel()!, ct).ConfigureAwait(false);
            var items = antwoord.Lijst(OndertitelJson.Default.ListBazarrMedia);
            if (items.FirstOrDefault(item => Past(item, v)) is { } gevonden) return gevonden;
            var totaal = antwoord.TryGetProperty("total", out var n) && n.TryGetInt32(out var getal) ? getal : (int?)null;
            if (items.Count < pageSize || totaal is { } aantal && start + items.Count >= aantal) break;
        }
        return null;
    }

    public async Task<string?> HaalAsync(string id, CancellationToken ct = default)
    {
        var token = id.StartsWith("bz:", StringComparison.Ordinal) ? id[3..] : "";
        if (!Guid.TryParseExact(token, "N", out _) || !paden.TryGetValue(token, out var pad)) return null;
        var cache = Path.Combine(cacheMap, "bestanden", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..32] + ".vtt");
        try { if (File.Exists(cache)) return await File.ReadAllTextAsync(cache, ct).ConfigureAwait(false); }
        catch (IOException) { }
        if (GeldigAdres() is not { } uri || string.IsNullOrWhiteSpace(sleutel())) return null;
        var url = Vraag(uri, "api/subtitles/contents?subtitlePath=" + Uri.EscapeDataString(pad));
        var antwoord = await BazarrApi.LeesAsync(http, url, sleutel()!, ct).ConfigureAwait(false);
        var cues = antwoord.Lijst(OndertitelJson.Default.ListBazarrCue);
        if (cues.Count == 0) return null;
        var srt = BouwSrt(cues);
        if (Encoding.UTF8.GetByteCount(srt) > MaxAntwoord) return null;
        var vtt = Vtt.Van(Encoding.UTF8.GetBytes(srt));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
            await File.WriteAllTextAsync(cache, vtt, ct).ConfigureAwait(false);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return vtt;
    }

    private Uri? GeldigAdres()
    {
        var waarde = adres()?.Trim().TrimEnd('/');
        if (!Uri.TryCreate(waarde, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0) return null;
        return new Uri(waarde + "/", UriKind.Absolute);
    }

    private static Uri Vraag(Uri basis, string pad) => new(basis, pad);

    private static bool Past(BazarrMedia item, Zoekvraag v)
    {
        var heeftId = !string.IsNullOrWhiteSpace(v.ImdbId) || v.TmdbId is not null || v.TvdbId is not null;
        var idMatch =
            !string.IsNullOrWhiteSpace(v.ImdbId) && string.Equals(item.ImdbId, v.ImdbId, StringComparison.OrdinalIgnoreCase) ||
            v.TmdbId is { } tmdb && item.TmdbId == tmdb ||
            v.TvdbId is { } tvdb && item.TvdbId == tvdb;
        return heeftId ? idMatch : Kaal(item.Titel) == Kaal(v.Titel) && (v.Jaar is null || item.Jaar == v.Jaar);
    }

    private static string Kaal(string? tekst) => string.Join(' ', (tekst ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim().ToLowerInvariant();
    private static string Taalcode(string? taal) => (taal ?? "").Split('-', StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToLowerInvariant();

    private static string BouwSrt(IReadOnlyList<BazarrCue> cues)
    {
        static long Milliseconden(BazarrTijd? tijd) => Math.Clamp((tijd?.TotaalSeconden ?? 0) * 1000L + (tijd?.Microseconden ?? 0) / 1000L, 0, 7L * 24 * 60 * 60 * 1000);
        static string Tijd(long ms) => $"{ms / 3_600_000:00}:{ms / 60_000 % 60:00}:{ms / 1000 % 60:00},{ms % 1000:000}";
        var sb = new StringBuilder();
        foreach (var cue in cues.Where(c => !string.IsNullOrWhiteSpace(c.Inhoud)).Take(20_000))
        {
            sb.Append(cue.Index > 0 ? cue.Index : 1).Append('\n')
                .Append(Tijd(Milliseconden(cue.Start))).Append(" --> ").Append(Tijd(Milliseconden(cue.Einde))).Append('\n')
                .AppendLine(cue.Inhoud).Append('\n');
        }
        return sb.ToString();
    }
}

internal static class BazarrApi
{
    public static async Task<JsonElement> LeesAsync(HttpClient http, Uri uri, string apiSleutel, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.TryAddWithoutValidation("X-API-KEY", apiSleutel);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw BronHulp.Fout((int)response.StatusCode);
        if (response.Content.Headers.ContentLength is > MaxAntwoord) throw new BronFout("Bazarr gaf een te groot antwoord.");
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var blok = new byte[32 * 1024];
        int gelezen;
        while ((gelezen = await stream.ReadAsync(blok, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + gelezen > MaxAntwoord) throw new BronFout("Bazarr gaf een te groot antwoord.");
            buffer.Write(blok, 0, gelezen);
        }
        try { return JsonDocument.Parse(buffer.ToArray()).RootElement.Clone(); }
        catch (JsonException) { throw new BronFout("Bazarr gaf een ongeldig antwoord."); }
    }

    private const int MaxAntwoord = 5 << 20;
}

internal static class BazarrElement
{
    public static List<T> Lijst<T>(this JsonElement root, System.Text.Json.Serialization.Metadata.JsonTypeInfo<List<T>> typeInfo)
    {
        var data = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var d) ? d : default;
        if (data.ValueKind != JsonValueKind.Array) return [];
        try { return data.Deserialize(typeInfo) ?? []; }
        catch (JsonException) { return []; }
    }
}

internal sealed record BazarrMedia(
    [property: JsonPropertyName("imdbId")] string? ImdbId,
    [property: JsonPropertyName("tmdbId")] int? TmdbId,
    [property: JsonPropertyName("tvdbId")] int? TvdbId,
    [property: JsonPropertyName("sonarrSeriesId")] int? SonarrSeriesId,
    [property: JsonPropertyName("title")] string? Titel,
    [property: JsonPropertyName("year")] string? JaarTekst,
    [property: JsonPropertyName("season")] int? Seizoen,
    [property: JsonPropertyName("episode")] int? Aflevering,
    [property: JsonPropertyName("subtitles")] List<BazarrSubtitel>? Ondertitels)
{
    [JsonIgnore] public int? Jaar => int.TryParse(JaarTekst, out var jaar) ? jaar : null;
}

internal sealed record BazarrSubtitel(
    [property: JsonPropertyName("code2")] string? Code2,
    [property: JsonPropertyName("forced")] bool? Forced,
    [property: JsonPropertyName("hi")] bool? Hi,
    [property: JsonPropertyName("path")] string? Pad);

internal sealed record BazarrCue(
    [property: JsonPropertyName("index")] int Index,
    [property: JsonPropertyName("content")] string? Inhoud,
    [property: JsonPropertyName("start")] BazarrTijd? Start,
    [property: JsonPropertyName("end")] BazarrTijd? Einde);

internal sealed record BazarrTijd(
    [property: JsonPropertyName("total_seconds")] long TotaalSeconden,
    [property: JsonPropertyName("microseconds")] long Microseconden);

