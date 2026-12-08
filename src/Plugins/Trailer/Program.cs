using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using NZBstreamer.Core.Nzb;
using NZBstreamer.PluginSdk;

var builder = Plugin.Bouwer(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, TrailerJson.Default));
var app = builder.Build().MetHealth();
var kern = app.Services.GetRequiredService<Kern>();
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
app.MapGet("/trailers", async (long? tmdb, string? spot, string? nzb, string? gezien, CancellationToken ct) =>
{
    var instellingen = await kern.InstellingenAsync(ct);
    if (instellingen.TryGetValue("aan", out var aan) && aan.ValueKind == JsonValueKind.False) return Results.Ok(new TrailerAntwoord([]));
    var uitgesloten = (gezien ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(100).ToHashSet(StringComparer.Ordinal);
    if (spot is { Length: > 0 and <= 250 })
    {
        try
        {
            var info = await kern.GetAsync("spots/" + Uri.EscapeDataString(spot) + "/metadata", ct);
            if (info.TryGetProperty("tmdbId", out var id) && id.TryGetInt64(out var parsed)) tmdb = parsed;
        }
        catch (HttpRequestException) { }
    }
    if (nzb is { Length: > 0 and <= 200 })
    {
        try
        {
            using var stream = new MemoryStream(await kern.GetBytesAsync("nzb/" + Uri.EscapeDataString(nzb) + "/bestand", ct));
            var titel = NzbParser.Lees(stream).Bestanden.Select(x => Path.GetFileNameWithoutExtension(x.Bestandsnaam)).FirstOrDefault(x => TrailerSelectie.IsVideo(x));
            if (titel is not null)
            {
                var gevonden = await kern.GetAsync("tmdb/zoeken?tekst=" + Uri.EscapeDataString(titel) + "&soort=film", ct);
                if (gevonden.ValueKind == JsonValueKind.Array && gevonden.GetArrayLength() > 0 && gevonden[0].TryGetProperty("tmdbId", out var id) && id.TryGetInt64(out var parsed)) tmdb = parsed;
            }
        }
        catch (HttpRequestException) { }
        catch (InvalidDataException) { }
    }

    IReadOnlyList<TrailerInfo> trailers;
    trailers = await TrailerSelectie.VanafBronnenAsync(async () =>
    {
        var pad = "tmdb/bioscoop" + (tmdb is > 0 ? "?tmdb=" + tmdb.Value : "");
        var data = await kern.GetAsync(pad, ct);
        return (IReadOnlyList<TrailerInfo>)(data.Deserialize(TrailerJson.Default.TrailerInfoArray) ?? []);
    }, () => KinoCheckCache.HaalAsync(http, ct));
    return Results.Ok(new TrailerAntwoord(TrailerSelectie.Kies(trailers, uitgesloten)));
});
app.Run();

public sealed record TrailerInfo(string Youtube, string Titel, string Soort);
sealed record TrailerAntwoord(IReadOnlyList<TrailerInfo> Trailers);
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(TrailerInfo))]
[JsonSerializable(typeof(TrailerInfo[]))]
[JsonSerializable(typeof(TrailerAntwoord))]
internal sealed partial class TrailerJson : JsonSerializerContext;

public static class TrailerSelectie
{
    public static IReadOnlyList<TrailerInfo> Kies(IEnumerable<TrailerInfo> trailers, ISet<string> uitgesloten) => trailers
        .Where(x => GeldigYouTube(x.Youtube) && !uitgesloten.Contains(x.Youtube))
        .DistinctBy(x => x.Youtube, StringComparer.Ordinal).Take(3).ToArray();

    public static bool GeldigYouTube(string id) => id.Length is > 0 and <= 20 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    public static bool IsVideo(string naam) => Path.GetExtension(naam).ToLowerInvariant() is ".mkv" or ".mp4" or ".m4v" or ".avi" or ".webm" or ".mov";

    public static async Task<IReadOnlyList<TrailerInfo>> VanafBronnenAsync(Func<Task<IReadOnlyList<TrailerInfo>>> tmdb, Func<Task<IReadOnlyList<TrailerInfo>>> kinoCheck)
    {
        try { return await tmdb(); }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Conflict)
        {
            try { return await kinoCheck(); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException) { return []; }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { return []; }
    }
}

static class KinoCheckCache
{
    private static readonly SemaphoreSlim Slot = new(1, 1);
    private static IReadOnlyList<TrailerInfo> trailers = [];
    private static DateTimeOffset geldigTot;

    public static async Task<IReadOnlyList<TrailerInfo>> HaalAsync(HttpClient client, CancellationToken ct)
    {
        if (geldigTot > DateTimeOffset.UtcNow) return trailers;
        await Slot.WaitAsync(ct);
        try
        {
            if (geldigTot > DateTimeOffset.UtcNow) return trailers;
            trailers = await KinoCheckAsync(client, ct);
            geldigTot = DateTimeOffset.UtcNow.AddHours(6);
            return trailers;
        }
        finally { Slot.Release(); }
    }

    private static async Task<IReadOnlyList<TrailerInfo>> KinoCheckAsync(HttpClient client, CancellationToken ct)
    {
        var uit = new List<TrailerInfo>();
        var gezien = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (pad, soort) in new[] { ("trending", "Populaire trailer"), ("latest", "Nieuwe trailer") })
        {
            try
            {
                using var response = await client.GetAsync($"https://api.kinocheck.com/trailers/{pad}?limit=6&language=en", ct);
                if (!response.IsSuccessStatusCode) continue;
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                var items = json.RootElement.ValueKind == JsonValueKind.Array ? json.RootElement.EnumerateArray().ToArray()
                    : json.RootElement.ValueKind == JsonValueKind.Object ? json.RootElement.EnumerateObject().Select(x => x.Value).ToArray() : [];
                foreach (var item in items)
                {
                    var id = item.TryGetProperty("youtube_video_id", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                    var titel = item.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
                    if (id is null || titel is null || !TrailerSelectie.GeldigYouTube(id) || !gezien.Add(id)) continue;
                    uit.Add(new(id, titel[..Math.Min(titel.Length, 120)], soort));
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { }
        }
        return uit;
    }
}
