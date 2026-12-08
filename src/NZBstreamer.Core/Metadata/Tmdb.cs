using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Core.Metadata;

/// <summary>Filminfo van TMDB (2.5). Afbeeldingen zijn volledige adressen op image.tmdb.org.</summary>
public sealed record FilmInfo(long TmdbId, string Soort, string Titel, int? Jaar, string? Overzicht, string? Poster, string? Achtergrond,
    string? ImdbId, double? Waardering, int? Stemmen, string[] Genres, string? Trailer = null);

/// <summary>TMDB gaf een fout (401 = sleutel ongeldig).</summary>
public sealed class TmdbFout(HttpStatusCode status, string melding) : Exception(melding)
{
    public HttpStatusCode Status { get; } = status;
}

/// <summary>
/// Zoekt films en series op TMDB met de eigen sleutel van de gebruiker (v3-sleutel of v4-token) en bewaart de uitkomst
/// in <c>data/metadata.db</c> (gevonden 30 dagen, niet gevonden 7 dagen). De sleutel komt nooit in logs of antwoorden.
/// </summary>
public sealed partial class Tmdb : IDisposable
{
    private const string Api = "https://api.themoviedb.org/3/";
    private const string Beeld = "https://image.tmdb.org/t/p/";
    private static readonly TimeSpan Gevonden = TimeSpan.FromDays(30), NietGevonden = TimeSpan.FromDays(7);

    private readonly HttpClient http;
    private readonly Func<string?> sleutel;
    private readonly Func<string> taal;
    private readonly string verbinding;
    private readonly Lock schrijven = new();

    public Tmdb(string map, Func<string?> sleutel, Func<string> taal, HttpMessageHandler? handler = null)
    {
        http = handler is null ? new HttpClient() : new HttpClient(handler);
        http.Timeout = TimeSpan.FromSeconds(15);
        this.sleutel = sleutel;
        this.taal = taal;
        Directory.CreateDirectory(map);
        verbinding = new SqliteConnectionStringBuilder { DataSource = Path.Combine(map, "metadata.db"), Pooling = false }.ToString();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS tmdb (sleutel TEXT PRIMARY KEY, json TEXT, opgehaald INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS tmdb_detail (sleutel TEXT PRIMARY KEY, json TEXT NOT NULL, opgehaald INTEGER NOT NULL);
            """;
        cmd.ExecuteNonQuery();
    }

    public bool Ingesteld => !string.IsNullOrWhiteSpace(sleutel());

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(verbinding);
        c.Open();
        return c;
    }

    /// <summary>Cachesleutel: film = titel+jaar, serie = alleen de titel (info per serie, niet per aflevering).</summary>
    internal static string Sleutel(ReleaseInfo r, string taal) =>
        (r.IsSerie ? "serie|" + ReleaseNaam.Normaal(r.Titel) : "film|" + ReleaseNaam.Normaal(r.Titel) + "|" + r.Jaar) + "|" + taal + "|2";      // "|2": opnieuw ophalen sinds de trailer erbij zit

    /// <summary>Info voor een release- of spottitel; null = niet gevonden. Gooit <see cref="TmdbFout"/> of HttpRequestException.</summary>
    public async Task<FilmInfo?> ZoekAsync(string titel, CancellationToken ct = default)
    {
        var r = ReleaseNaam.Lees(titel);
        var t = taal();
        var k = Sleutel(r, t);
        if (UitCache(k) is { } bewaard) return bewaard.Info;

        var info = r.IsSerie ? await ZoekSoortAsync("tv", r.Titel, null, t, ct)
            : await ZoekSoortAsync("movie", r.Titel, r.Jaar, t, ct) ?? (r.Jaar is null ? null : await ZoekSoortAsync("movie", r.Titel, null, t, ct));
        Bewaar(k, info);
        return info;
    }

    /// <summary>Controleert de sleutel (voor de testknop).</summary>
    public async Task TestAsync(CancellationToken ct = default) => (await HaalAsync("configuration", [], ct)).Dispose();
    public async Task TestAsync(string? testSleutel, CancellationToken ct = default) => (await HaalAsync("configuration", [], ct, testSleutel)).Dispose();
    public void Dispose() => http.Dispose();

    private async Task<FilmInfo?> ZoekSoortAsync(string soort, string titel, int? jaar, string t, CancellationToken ct)
    {
        var vraag = new List<(string, string)> { ("query", titel), ("language", t), ("include_adult", "false") };
        if (jaar is { } j) vraag.Add((soort == "movie" ? "year" : "first_air_date_year", j.ToString(CultureInfo.InvariantCulture)));
        long id;
        using (var zoek = await HaalAsync("search/" + soort, vraag, ct))
        {
            var res = zoek.RootElement.GetProperty("results");
            if (res.GetArrayLength() == 0) return null;
            id = res[0].GetProperty("id").GetInt64();
        }
        using var d = await HaalAsync($"{soort}/{id}", [("language", t), ("append_to_response", "external_ids,videos"), ("include_video_language", t.Split('-')[0] + ",en,null")], ct);
        return Lees(d.RootElement, soort == "tv" ? "serie" : "film");
    }

    internal static FilmInfo Lees(JsonElement e, string soort)
    {
        string? S(string naam) => e.TryGetProperty(naam, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
        var datum = S(soort == "serie" ? "first_air_date" : "release_date");
        int? jaar = datum is { Length: >= 4 } && int.TryParse(datum.AsSpan(0, 4), CultureInfo.InvariantCulture, out var j) ? j : null;
        var imdb = e.TryGetProperty("external_ids", out var x) && x.TryGetProperty("imdb_id", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString() : S("imdb_id");
        var genres = e.TryGetProperty("genres", out var g) && g.ValueKind == JsonValueKind.Array
            ? g.EnumerateArray().Select(n => n.TryGetProperty("name", out var nm) ? nm.GetString() : null).OfType<string>().ToArray() : [];
        double? cijfer = e.TryGetProperty("vote_average", out var va) && va.TryGetDouble(out var dv) && dv > 0 ? Math.Round(dv, 1) : null;
        int? stemmen = e.TryGetProperty("vote_count", out var vc) && vc.TryGetInt32(out var iv) && iv > 0 ? iv : null;
        return new FilmInfo(e.GetProperty("id").GetInt64(), soort, S(soort == "serie" ? "name" : "title") ?? "", jaar, S("overview"),
            S("poster_path") is { } p ? Beeld + "w342" + p : null, S("backdrop_path") is { } a ? Beeld + "w1280" + a : null,
            string.IsNullOrEmpty(imdb) ? null : imdb, cijfer, stemmen, genres, S("trailer") ?? Trailer(e));
    }

    /// <summary>Beste YouTube-trailer uit "videos": officiële trailer eerst, anders een andere trailer of teaser.</summary>
    private static string? Trailer(JsonElement e)
    {
        if (!e.TryGetProperty("videos", out var v) || !v.TryGetProperty("results", out var res) || res.ValueKind != JsonValueKind.Array) return null;
        static string T(JsonElement x, string naam) => x.TryGetProperty(naam, out var w) && w.ValueKind == JsonValueKind.String ? w.GetString()! : "";
        var sleutel = res.EnumerateArray()
            .Where(x => T(x, "site") == "YouTube" && T(x, "type") is "Trailer" or "Teaser")
            .OrderBy(x => T(x, "type") == "Trailer" ? 0 : 1)
            .ThenBy(x => x.TryGetProperty("official", out var o) && o.ValueKind == JsonValueKind.True ? 0 : 1)
            .Select(x => T(x, "key"))
            .FirstOrDefault(k => k.Length is > 0 and <= 20 && k.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'));
        return sleutel is null ? null : "https://www.youtube.com/watch?v=" + sleutel;
    }

    private async Task<JsonDocument> HaalAsync(string pad, List<(string Naam, string Waarde)> vraag, CancellationToken ct, string? sleutelOverride = null)
    {
        var s = (sleutelOverride ?? sleutel())?.Trim();
        if (string.IsNullOrEmpty(s)) throw new TmdbFout(HttpStatusCode.Unauthorized, "Geen TMDB-sleutel ingesteld.");
        var token = s.StartsWith("eyJ", StringComparison.Ordinal);          // v4-leestoken (JWT); anders v3-sleutel
        if (!token) vraag = [.. vraag, ("api_key", s)];
        var url = Api + pad + "?" + string.Join('&', vraag.Select(q => Uri.EscapeDataString(q.Naam) + "=" + Uri.EscapeDataString(q.Waarde)));
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (token) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var resp = await http.SendAsync(req, ct);
        if (resp.StatusCode == HttpStatusCode.Unauthorized) throw new TmdbFout(resp.StatusCode, "TMDB weigert de sleutel.");
        if (!resp.IsSuccessStatusCode) throw new TmdbFout(resp.StatusCode, $"TMDB antwoordde {(int)resp.StatusCode}.");
        await using var stroom = await resp.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stroom, cancellationToken: ct);
    }

    private sealed record Bewaard(FilmInfo? Info);

    private Bewaard? UitCache(string k)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT json, opgehaald FROM tmdb WHERE sleutel = $a";
        cmd.Parameters.AddWithValue("$a", k);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        var leeftijd = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(1));
        if (r.IsDBNull(0)) return leeftijd < NietGevonden ? new Bewaard(null) : null;
        if (leeftijd >= Gevonden) return null;
        using var d = JsonDocument.Parse(r.GetString(0));
        return new Bewaard(Lees(d.RootElement, d.RootElement.GetProperty("soort").GetString()!));
    }

    private void Bewaar(string k, FilmInfo? info)
    {
        string? json = null;
        if (info is not null)
        {
            // Eigen compacte vorm in TMDB-veldnamen, zodat Lees() hem terugleest (geen reflectie nodig voor AOT).
            using var ms = new MemoryStream();
            using (var w = new Utf8JsonWriter(ms))
            {
                var serie = info.Soort == "serie";
                w.WriteStartObject();
                w.WriteNumber("id", info.TmdbId);
                w.WriteString("soort", info.Soort);
                w.WriteString(serie ? "name" : "title", info.Titel);
                if (info.Jaar is { } j) w.WriteString(serie ? "first_air_date" : "release_date", $"{j:0000}-01-01");
                if (info.Overzicht is { } o) w.WriteString("overview", o);
                if (info.Poster is { } p) w.WriteString("poster_path", p[(Beeld.Length + 4)..]);
                if (info.Achtergrond is { } a) w.WriteString("backdrop_path", a[(Beeld.Length + 5)..]);
                if (info.ImdbId is { } i) w.WriteString("imdb_id", i);
                if (info.Waardering is { } v) w.WriteNumber("vote_average", v);
                if (info.Stemmen is { } s) w.WriteNumber("vote_count", s);
                if (info.Trailer is { } tr) w.WriteString("trailer", tr);
                w.WriteStartArray("genres");
                foreach (var g in info.Genres) { w.WriteStartObject(); w.WriteString("name", g); w.WriteEndObject(); }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            json = System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }
        lock (schrijven)
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO tmdb (sleutel, json, opgehaald) VALUES ($a, $b, $c)";
            cmd.Parameters.AddWithValue("$a", k);
            cmd.Parameters.AddWithValue("$b", (object?)json ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$c", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            cmd.ExecuteNonQuery();
        }
    }
}
