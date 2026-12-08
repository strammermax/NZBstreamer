using System.Globalization;
using System.Text.Json;

namespace NZBstreamer.Core.Metadata;

public sealed record TmdbTreffer(long TmdbId, string Soort, string Titel, int? Jaar, string? Omschrijving,
    string? Releasedatum, string? Poster);

public sealed partial class Tmdb
{
    /// <summary>Zoekt meerdere titels zonder de TMDB-sleutel aan de aanroeper te geven.</summary>
    public async Task<IReadOnlyList<TmdbTreffer>> ZoekLijstAsync(string tekst, string? soort = null, CancellationToken ct = default)
    {
        tekst = tekst.Trim();
        if (tekst.Length is 0 or > 200) return [];
        if (soort is not (null or "film" or "serie")) throw new ArgumentException("Soort moet film of serie zijn.");
        var taalCode = taal();
        var typen = soort is null ? new[] { "movie", "tv" } : [soort == "film" ? "movie" : "tv"];
        var uit = new List<TmdbTreffer>();
        foreach (var type in typen)
        {
            using var doc = await HaalAsync("search/" + type, [("query", tekst), ("language", taalCode), ("include_adult", "false")], ct);
            foreach (var item in doc.RootElement.GetProperty("results").EnumerateArray())
            {
                string? S(string naam) => item.TryGetProperty(naam, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                var datum = S(type == "tv" ? "first_air_date" : "release_date");
                int? jaar = datum is { Length: >= 4 } && int.TryParse(datum.AsSpan(0,4), CultureInfo.InvariantCulture, out var j) ? j : null;
                var poster = S("poster_path");
                uit.Add(new(item.GetProperty("id").GetInt64(), type == "tv" ? "serie" : "film",
                    S(type == "tv" ? "name" : "title") ?? "", jaar, S("overview"), datum,
                    string.IsNullOrEmpty(poster) ? null : Beeld + "w342" + poster));
            }
        }
        return uit.OrderByDescending(x => x.Jaar).ThenBy(x => x.Titel, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}
