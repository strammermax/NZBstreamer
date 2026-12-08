using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace NZBstreamer.Core.Metadata;

public sealed record BioscoopTrailer(string Youtube, string Titel, string Soort);
public sealed record BioscoopKandidaat(long Id, string Titel, string Soort, double Populariteit, int[] Genres);

public static class BioscoopSortering
{
    public static IReadOnlyList<BioscoopKandidaat> Rangschik(IEnumerable<BioscoopKandidaat> kandidaten, ISet<int> genres, long? overslaan = null) =>
        kandidaten.Where(x => x.Id != overslaan && x.Titel.Length > 0)
            .DistinctBy(x => x.Id)
            .OrderByDescending(x => x.Genres.Count(genres.Contains))
            .ThenByDescending(x => x.Populariteit).Take(24).ToArray();
}

public sealed partial class Tmdb
{
    private static readonly ConcurrentDictionary<string, (DateTimeOffset Tot, IReadOnlyList<BioscoopTrailer> Waarde)> BioscoopCache = new();

    /// <summary>Trailers van Nederlandse bioscoopfilms; TMDB-sleutels blijven uitsluitend op de server.</summary>
    public async Task<IReadOnlyList<BioscoopTrailer>> BioscoopTrailersAsync(long? tmdbId, CancellationToken ct = default)
    {
        var cacheKey = tmdbId?.ToString(CultureInfo.InvariantCulture) ?? "geen-genrefilm";
        if (BioscoopCache.TryGetValue(cacheKey, out var cached) && cached.Tot > DateTimeOffset.UtcNow) return cached.Waarde;
        var genres = new HashSet<int>();
        if (tmdbId is > 0)
        {
            using var doel = await HaalAsync($"movie/{tmdbId}", [("language", "nl-NL")], ct);
            if (doel.RootElement.TryGetProperty("genres", out var gs) && gs.ValueKind == JsonValueKind.Array)
                foreach (var g in gs.EnumerateArray()) if (g.TryGetProperty("id", out var id) && id.TryGetInt32(out var genre)) genres.Add(genre);
        }

        var kandidaten = new Dictionary<long, (string Titel, string Soort, double Populariteit, int[] Genres)>();
        foreach (var (pad, soort) in new[] { ("movie/now_playing", "Nu in de bioscoop"), ("movie/upcoming", "Binnenkort in de bioscoop") })
        {
            using var lijst = await HaalAsync(pad, [("language", "nl-NL"), ("region", "NL")], ct);
            if (!lijst.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array) continue;
            foreach (var f in results.EnumerateArray())
            {
                if (!f.TryGetProperty("id", out var id) || !id.TryGetInt64(out var filmId) || filmId <= 0) continue;
                var titel = String(f, "title");
                if (titel.Length == 0 || filmId == tmdbId) continue;
                var populariteit = f.TryGetProperty("popularity", out var pop) && pop.TryGetDouble(out var p) ? p : 0;
                var filmGenres = f.TryGetProperty("genre_ids", out var gs) && gs.ValueKind == JsonValueKind.Array
                    ? gs.EnumerateArray().Where(x => x.TryGetInt32(out _)).Select(x => x.GetInt32()).ToArray() : [];
                if (!kandidaten.ContainsKey(filmId)) kandidaten[filmId] = (titel, soort, populariteit, filmGenres);
            }
        }

        var uit = new List<BioscoopTrailer>(3);
        foreach (var film in BioscoopSortering.Rangschik(kandidaten.Select(x => new BioscoopKandidaat(x.Key, x.Value.Titel, x.Value.Soort, x.Value.Populariteit, x.Value.Genres)), genres, tmdbId))
        {
            string? youtube = null;
            foreach (var taal in new[] { "nl-NL", "en-US" })
            {
                using var videos = await HaalAsync($"movie/{film.Id}/videos", [("language", taal), ("include_video_language", "nl,en,null")], ct);
                youtube = BesteYouTube(videos.RootElement);
                if (youtube is not null) break;
            }
            if (youtube is not null) uit.Add(new(youtube, film.Titel, film.Soort));
            if (uit.Count == 3) break;
        }
        BioscoopCache[cacheKey] = (DateTimeOffset.UtcNow.AddHours(6), uit);
        return uit;
    }

    internal static string? BesteYouTube(JsonElement response)
    {
        if (!response.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array) return null;
        return results.EnumerateArray().Where(v => String(v, "site") == "YouTube" && String(v, "type") is "Trailer" or "Teaser")
            .OrderBy(v => String(v, "type") == "Trailer" ? 0 : 1)
            .ThenBy(v => v.TryGetProperty("official", out var official) && official.ValueKind == JsonValueKind.True ? 0 : 1)
            .Select(v => String(v, "key"))
            .FirstOrDefault(k => k.Length is > 0 and <= 20 && k.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'));
    }

    private static string String(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
