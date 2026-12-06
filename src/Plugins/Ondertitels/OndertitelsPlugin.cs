using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using NZBstreamer.Plugins.Ondertitels;
using NZBstreamer.PluginSdk;

// Plugin "ondertitels" (5.6). Bereikbaar via de kern als /api/plugin/ondertitels/…
//   GET /zoek?titel=&jaar=&seizoen=&aflevering=&imdb=&tmdb=&release=&hash=  → Gevonden[] (beste eerst)
//   GET /ondertitel/{id}                              → text/vtt
var builder = Plugin.Bouwer(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, OndertitelJson.Default));
var app = builder.Build().MetHealth();
var kern = app.Services.GetRequiredService<Kern>();

// Instellingen kort onthouden (wijzigingen in het pluginscherm zijn binnen een minuut actief).
Dictionary<string, JsonElement> instellingen = [];
var gelezen = DateTime.MinValue;
async Task<Dictionary<string, JsonElement>> Instellingen()
{
    if (DateTime.UtcNow - gelezen > TimeSpan.FromMinutes(1)) { instellingen = await kern.InstellingenAsync(); gelezen = DateTime.UtcNow; }
    return instellingen;
}
string? Tekst(Dictionary<string, JsonElement> i, string k) => i.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
string? sleutel = null;
var os = new OpenSubtitles(http, Path.Combine(kern.DataMap, "cache"), () => sleutel);

app.MapGet("/zoek", async (string titel, int? jaar, int? seizoen, int? aflevering, string? imdb, int? tmdb, string? release, string? hash, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(titel) || titel.Length > 200) return Results.BadRequest();
    var i = await Instellingen();
    sleutel = Tekst(i, "opensubtitlesSleutel");
    var talen = (Tekst(i, "talen") ?? "nl,en").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(t => t.Length is 2 or 5 && t.All(c => char.IsAsciiLetter(c) || c == '-')).Select(t => t.ToLowerInvariant()).Distinct().Take(5).ToList();
    if (talen.Count == 0) talen = ["nl", "en"];
    try { return Results.Ok(await os.ZoekAsync(new Zoekvraag(titel, jaar, seizoen, aflevering, imdb, tmdb, release, hash), talen, ct)); }
    catch (BronFout e) { return Results.Problem(e.Message, statusCode: e.Status); }
});

app.MapGet("/ondertitel/{id}", async (string id, CancellationToken ct) =>
{
    sleutel = Tekst(await Instellingen(), "opensubtitlesSleutel");
    try { return await os.HaalAsync(id, ct) is { } vtt ? Results.Text(vtt, "text/vtt; charset=utf-8") : Results.NotFound(); }
    catch (BronFout e) { return Results.Problem(e.Message, statusCode: e.Status); }
    catch (HttpRequestException) { return Results.Problem("Ondertitel ophalen mislukt.", statusCode: 502); }
});

app.Run();
