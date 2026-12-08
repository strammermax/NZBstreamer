using System.Text.Json;
using System.Text.Json.Serialization;
using NZBstreamer.Core.Spotnet;
using NZBstreamer.PluginSdk;
using NZBstreamer.Plugins.Wensenlijst;

var builder = Plugin.Bouwer(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, WensenJson.Default));
var app = builder.Build();
var kern = app.Services.GetRequiredService<Kern>();
var opslag = new WensenOpslag(kern.DataMap);

long Gebruiker(HttpContext ctx) => long.TryParse(ctx.Request.Headers["X-NZB-Gebruiker-Id"], out var id) ? id : 0;
app.MapGet("/zoeken", async (string tekst, string? soort, HttpContext ctx, CancellationToken ct) =>
{
    if (tekst.Length is 0 or > 200 || soort is not (null or "film" or "serie")) return Results.BadRequest(new { melding = "Zoektekst of soort is ongeldig." });
    try
    {
        var tmdb = await kern.GetAsync("tmdb/zoeken?tekst=" + Uri.EscapeDataString(tekst) + (soort is null ? "" : "&soort=" + soort), ct);
        var spots = await SpotsAsync(tekst, ct);
        var wensen = opslag.Lijst(Gebruiker(ctx));
        var resultaten = tmdb.EnumerateArray().Select(t =>
        {
            var id = t.GetProperty("tmdbId").GetInt64(); var type = t.GetProperty("soort").GetString() ?? "film";
            var titel = t.GetProperty("titel").GetString() ?? ""; var jaar = t.TryGetProperty("jaar", out var j) && j.ValueKind == JsonValueKind.Number ? j.GetInt32() : (int?)null;
            var ids = spots.Where(s => WensMatch.Past(s.Title, type, titel, jaar)).Select(s => s.Id).Distinct().ToArray();
            return new ZoekTreffer(id,type,titel,jaar,NullableString(t,"omschrijving"),NullableString(t,"releasedatum"),NullableString(t,"poster"),wensen.Any(w=>w.TmdbId==id&&w.Soort==type),ids);
        }).ToArray();
        return Results.Ok(new ZoekAntwoord(true,resultaten));
    }
    catch (HttpRequestException) { return Results.Ok(new ZoekAntwoord(false,[])); }
}
).WithName("WensenlijstZoeken");

app.MapGet("/wensen", (HttpContext ctx) => Results.Ok(opslag.Lijst(Gebruiker(ctx))));
app.MapPost("/wensen", async (WensAanmaken w, HttpContext ctx, CancellationToken ct) =>
{
    long id;
    try { id=opslag.VoegToe(Gebruiker(ctx),w); }
    catch (ArgumentException e) { return Results.BadRequest(new { melding=e.Message }); }
    var wens=opslag.Haal(Gebruiker(ctx),id)!;
    try
    {
        var spots=await SpotsAsync(wens.Titel,ct);
        var hit=spots.FirstOrDefault(s=>WensMatch.Past(wens,s.Title));
        if(hit is not null) await MeldGevondenAsync(wens,hit.Id,ct);
    }
    catch(HttpRequestException) { }
    return Results.Ok(opslag.Haal(Gebruiker(ctx),id));
});
app.MapDelete("/wensen/{id:long}", (long id,HttpContext ctx)=>opslag.Verwijder(Gebruiker(ctx),id)?Results.NoContent():Results.NotFound());

app.MapGebeurtenisMetGebruiker(async (soort, _, userId, ct) =>
{
    if (soort == "gebruiker-verwijderd" && userId is { } uid) { opslag.VerwijderGebruiker(uid); return; }
    if (soort != "spots-nieuw") return;
    var wensen=opslag.Alle(); if(wensen.Count==0) { opslag.BewaarSync(DateTimeOffset.UtcNow.UtcTicks); return; }
    var vanaf=opslag.LaatsteSync() is { } ticks ? new DateTimeOffset(ticks,TimeSpan.Zero) : DateTimeOffset.UtcNow.AddDays(-1);
    var spots=await SpotsAsync(null,ct,vanaf);
    foreach(var wens in wensen)
    {
        var hit=spots.FirstOrDefault(s=>WensMatch.Past(wens,s.Title));
        if(hit is not null) await MeldGevondenAsync(wens,hit.Id,ct);
    }
    opslag.BewaarSync(spots.Count>0?spots.Max(s=>s.Date).UtcTicks:DateTimeOffset.UtcNow.UtcTicks);
});

app.MapGet("/health", (RequestDelegate)(c => c.Response.WriteAsync("ok")));
app.Run();

async Task<List<SpotMatch>> SpotsAsync(string? tekst,CancellationToken ct,DateTimeOffset? sinds=null)
{
    var q="spots?categorie=0&perPagina=200"+(tekst is null?"":"&tekst="+Uri.EscapeDataString(tekst))+(sinds is null?"":"&sinds="+Uri.EscapeDataString(sinds.Value.ToString("O")));
    var json=await kern.GetAsync(q,ct);
    if(!json.TryGetProperty("spots",out var rows)||rows.ValueKind!=JsonValueKind.Array)return [];
    return rows.EnumerateArray().Select(x=>new SpotMatch(x.GetProperty("messageId").GetString()??"",x.GetProperty("titel").GetString()??"",
        x.GetProperty("datum").GetDateTimeOffset(), ReleaseNaam.Lees(x.GetProperty("titel").GetString()??"").Jaar,
        ReleaseNaam.Lees(x.GetProperty("titel").GetString()??"").Seizoen)).ToList();
}

async Task MeldGevondenAsync(Wens wens,string spotId,CancellationToken ct)
{
    if(!opslag.MarkeerTreffer(wens.Id,spotId))return;
    var m=new PluginMeldingAanmaken(wens.GebruikerId,"wens",$"{wens.Titel} gevonden","Er is een passende spot gevonden.","/spots/"+Uri.EscapeDataString(spotId),"gelukt",wens.Poster,"wens:"+wens.Id);
    await kern.PostAsync("meldingen",JsonSerializer.SerializeToElement(m,WensenJson.Default.PluginMeldingAanmaken),ct);
}

static string? NullableString(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
sealed record SpotMatch(string Id,string Title,DateTimeOffset Date,int? Year,int? Season);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Wens))]
[JsonSerializable(typeof(List<Wens>))]
[JsonSerializable(typeof(WensAanmaken))]
[JsonSerializable(typeof(ZoekTreffer))]
[JsonSerializable(typeof(ZoekAntwoord))]
[JsonSerializable(typeof(PluginMeldingAanmaken))]
internal sealed partial class WensenJson : JsonSerializerContext;
