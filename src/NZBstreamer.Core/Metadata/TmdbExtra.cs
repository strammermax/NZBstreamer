using System.Text.Json;
using System.Text.Json.Serialization;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Core.Metadata;

/// <summary>Regisseur (bij series: bedenker) of acteur; de foto is een volledig adres op image.tmdb.org.</summary>
public sealed record Persoon(string Naam, string? Rol, string? Foto, long? Id = null);

/// <summary>Verwante titel volgens TMDB.</summary>
public sealed record Verwant(long TmdbId, string Titel, string? OrigineleTitel, int? Jaar, string? Poster, double? Waardering);

/// <summary>Cast en verwante titels bij een film of serie.</summary>
public sealed record FilmExtra(Persoon[] Regie, Persoon[] Cast, Verwant[] Verwant);

/// <summary>Verwante titel waarvan ook een eigen spot bestaat.</summary>
public sealed record EigenSpot(string MessageId, string Titel, int? Jaar, string? Poster, double? Waardering);

[JsonSerializable(typeof(FilmExtra))]
internal sealed partial class TmdbJson : JsonSerializerContext;

public sealed partial class Tmdb
{
    /// <summary>Cast en verwante titels; 30 dagen bewaard. Gooit <see cref="TmdbFout"/> of HttpRequestException.</summary>
    public async Task<FilmExtra> ExtraAsync(FilmInfo info, CancellationToken ct = default)
    {
        var t = taal();
        var soort = info.Soort == "serie" ? "tv" : "movie";
        var k = $"extra2|{soort}|{info.TmdbId}|{t}";
        if (Ruw(k) is { } bewaard && JsonSerializer.Deserialize(bewaard, TmdbJson.Default.FilmExtra) is { } uit) return uit;

        using var d = await HaalAsync($"{soort}/{info.TmdbId}", [("language", t), ("append_to_response", "credits,recommendations,similar")], ct);
        var extra = LeesExtra(d.RootElement, info.TmdbId);
        ZetRuw(k, JsonSerializer.Serialize(extra, TmdbJson.Default.FilmExtra));
        return extra;
    }

    private static FilmExtra LeesExtra(JsonElement e, long eigen)
    {
        static string? S(JsonElement x, string naam) => x.TryGetProperty(naam, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
        static IEnumerable<JsonElement> Lijst(JsonElement x, string deel, string naam) =>
            x.TryGetProperty(deel, out var d) && d.TryGetProperty(naam, out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray() : [];
        static Persoon P(JsonElement x, string? rol) => new(S(x, "name") ?? "", rol, S(x, "profile_path") is { } f ? Beeld + "w185" + f : null,
            x.TryGetProperty("id", out var nr) && nr.TryGetInt64(out var id) ? id : null);

        var regie = e.TryGetProperty("created_by", out var c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() > 0
            ? c.EnumerateArray().Select(x => P(x, "Bedenker"))
            : Lijst(e, "credits", "crew").Where(x => S(x, "job") == "Director").Select(x => P(x, "Regie"));
        var cast = Lijst(e, "credits", "cast").Select(x => P(x, S(x, "character")));
        var verwant = Lijst(e, "recommendations", "results").Concat(Lijst(e, "similar", "results"))
            .Where(x => x.TryGetProperty("id", out var i) && i.GetInt64() != eigen)
            .DistinctBy(x => x.GetProperty("id").GetInt64())
            .Select(x => new Verwant(x.GetProperty("id").GetInt64(), S(x, "title") ?? S(x, "name") ?? "", S(x, "original_title") ?? S(x, "original_name"),
                (S(x, "release_date") ?? S(x, "first_air_date")) is { Length: >= 4 } datum && int.TryParse(datum.AsSpan(0, 4), out var j) ? j : null,
                S(x, "poster_path") is { } p ? Beeld + "w342" + p : null,
                x.TryGetProperty("vote_average", out var va) && va.TryGetDouble(out var cijfer) && cijfer > 0 ? Math.Round(cijfer, 1) : null))
            .Where(v => v.Titel.Length > 0);
        return new FilmExtra([.. regie.Where(p => p.Naam.Length > 0).Take(2)], [.. cast.Where(p => p.Naam.Length > 0).Take(12)], [.. verwant.Take(40)]);
    }

    /// <summary>
    /// Welke verwante titels staan ook in de eigen spots? Vergelijkt de titel uit de spotnaam met de vertaalde en de
    /// originele titel; het jaar mag één schelen.
    /// </summary>
    public static List<EigenSpot> InEigenSpots(IEnumerable<Verwant> verwant, SpotIndex index, int max = 12)
    {
        var uit = new List<EigenSpot>();
        foreach (var v in verwant)
        {
            if (uit.Count >= max) break;
            var namen = new[] { v.Titel, v.OrigineleTitel }.OfType<string>().Where(n => ReleaseNaam.Normaal(n).Length > 0).Distinct().ToList();
            foreach (var naam in namen)
            {
                var doel = ReleaseNaam.Normaal(naam);
                var spot = index.Zoek(new SpotZoekVraag(naam, Categorie: 0, PerPagina: 40, Veld: "titel")).Spots.FirstOrDefault(s =>
                {
                    var r = ReleaseNaam.Lees(s.Titel);
                    return ReleaseNaam.Normaal(r.Titel) == doel && (r.IsSerie || r.Jaar is null || v.Jaar is null || Math.Abs(r.Jaar.Value - v.Jaar.Value) <= 1);
                });
                if (spot is null) continue;
                uit.Add(new EigenSpot(spot.MessageId, v.Titel, v.Jaar, v.Poster, v.Waardering));
                break;
            }
        }
        return uit;
    }

    private string? Ruw(string k)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT json FROM tmdb WHERE sleutel = $a AND opgehaald > $b";
        cmd.Parameters.AddWithValue("$a", k);
        cmd.Parameters.AddWithValue("$b", (DateTimeOffset.UtcNow - Gevonden).ToUnixTimeSeconds());
        return cmd.ExecuteScalar() as string;
    }

    private void ZetRuw(string k, string json)
    {
        lock (schrijven)
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO tmdb (sleutel, json, opgehaald) VALUES ($a, $b, $c)";
            cmd.Parameters.AddWithValue("$a", k);
            cmd.Parameters.AddWithValue("$b", json);
            cmd.Parameters.AddWithValue("$c", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            cmd.ExecuteNonQuery();
        }
    }
}
