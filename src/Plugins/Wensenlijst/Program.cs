using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net;
using NZBstreamer.Core.Metadata;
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
    if (tekst.Length is 0 or > 200 || soort is not (null or "film" or "serie")) return Results.Json(new PluginMelding("Zoektekst of soort is ongeldig."),WensenJson.Default.PluginMelding,statusCode:400);
    try
    {
        var tmdb = await kern.GetAsync("tmdb/zoeken?tekst=" + Uri.EscapeDataString(tekst) + (soort is null ? "" : "&soort=" + soort), ct);
        List<SpotMatch> spots=[];
        try { spots=await SpotsAsync(tekst,ct); } catch(HttpRequestException) { }
        var wensen = opslag.Lijst(Gebruiker(ctx));
        var resultaten = tmdb.EnumerateArray().Select(t =>
        {
            var id = t.GetProperty("tmdbId").GetInt64(); var type = t.GetProperty("soort").GetString() ?? "film";
            var titel = t.GetProperty("titel").GetString() ?? ""; var jaar = t.TryGetProperty("jaar", out var j) && j.ValueKind == JsonValueKind.Number ? j.GetInt32() : (int?)null;
            var spot = spots.Where(s => WensMatch.Past(s.Title, type, titel, jaar)).OrderByDescending(s => s.Date).Select(s => s.Id).FirstOrDefault();
            return new ZoekTreffer(id,type,titel,jaar,NullableString(t,"poster"),NullableString(t,"omschrijving")??"",NullableString(t,"releaseDatum")??NullableString(t,"releasedatum"),wensen.FirstOrDefault(w=>w.TmdbId==id&&w.Soort==type)?.Id,spot);
        }).ToArray();
        return Results.Ok(new ZoekAntwoord(resultaten));
    }
    catch (HttpRequestException e) when(e.StatusCode==HttpStatusCode.Conflict){return Results.Json(new PluginMelding("Stel Posters en een TMDB-sleutel in."),WensenJson.Default.PluginMelding,statusCode:409);}
    catch (HttpRequestException) { return Results.Json(new PluginMelding("TMDB is niet bereikbaar."),WensenJson.Default.PluginMelding,statusCode:502); }
}
).WithName("WensenlijstZoeken");

app.MapGet("/wensen", (HttpContext ctx) => Results.Ok(opslag.Lijst(Gebruiker(ctx))));
app.MapGet("/automatisch",(HttpContext ctx)=>Results.Ok(opslag.Automatisch(Gebruiker(ctx))));
app.MapPut("/automatisch",(WensAutomatisch w,HttpContext ctx)=>opslag.ZetAutomatisch(Gebruiker(ctx),w)?Results.Ok(w):Results.BadRequest(new PluginMelding("Minimumresolutie moet leeg zijn of tussen 240 en 8640 liggen.")));
app.MapPost("/wensen/{wensId:long}/upgrade", async (long wensId,WensUpgradeAanvraag v,HttpContext ctx,CancellationToken ct) =>
{
    if(v.MinimumResolutie is <240 or >8640)return Results.BadRequest(new PluginMelding("Minimumresolutie moet tussen 240 en 8640 liggen."));
    var wens=opslag.Haal(Gebruiker(ctx),wensId);if(wens is null)return Results.NotFound(new PluginMelding("Wens niet gevonden."));
    if(wens.SpotId is null)return Results.Conflict(new PluginMelding("Er is nog geen huidige spot om te upgraden."));
    try
    {
        var spots=await SpotsAsync(wens.Titel,ct);var huidig=spots.FirstOrDefault(x=>x.Id==wens.SpotId);if(huidig is null)return Results.Conflict(new PluginMelding("De huidige release kan niet worden vergeleken."));var nu=Resolutie(huidig.Title);
        var kandidaat=spots.Where(x=>WensMatch.Past(wens,x.Title)&&Resolutie(x.Title)>=v.MinimumResolutie&&Resolutie(x.Title)>nu).OrderByDescending(x=>Resolutie(x.Title)).ThenByDescending(x=>x.Date).FirstOrDefault();
        if(kandidaat is null)return Results.Conflict(new PluginMelding("Geen hogere passende versie gevonden."));
        var nzb=await kern.PostAsync("spots/"+Uri.EscapeDataString(kandidaat.Id)+"/nzb",null,ct);if(!nzb.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.String)return Results.Json(new PluginMelding("De NZB kon niet worden klaargezet."),WensenJson.Default.PluginMelding,statusCode:502);
        var nzbId=id.GetString()!;
        var upgrade=new WensUpgrade(Guid.NewGuid().ToString("N"),wens.GebruikerId,wens.Id,huidig.Id,kandidaat.Id,nzbId,"downloaden");
        if(!opslag.StartUpgrade(upgrade))return Results.Conflict(new PluginMelding("Er loopt al een upgrade voor deze wens."));
        try{await kern.PostAsync("download/"+Uri.EscapeDataString(nzbId)+"?alles=true",null,ct);}
        catch(HttpRequestException){opslag.WerkUpgrade(upgrade,"fout",0,"De download kon niet worden gestart.");return Results.Json(new PluginMelding("De download kon niet worden gestart."),WensenJson.Default.PluginMelding,statusCode:502);}
        _=VolgUpgradeAsync(upgrade,app.Lifetime.ApplicationStopping);
        return Results.Accepted("/api/plugin/wensenlijst/upgrades/"+upgrade.TaakId,new WensUpgradeStatus(upgrade.TaakId,"downloaden",0,wens.SpotId,kandidaat.Id,null));
    }
    catch(HttpRequestException){return Results.Json(new PluginMelding("De upgrade kon niet worden gestart."),WensenJson.Default.PluginMelding,statusCode:502);}
});
app.MapGet("/upgrades/{taakId}",async (string taakId,HttpContext ctx,CancellationToken ct)=>
{
    var taak=opslag.Upgrade(Gebruiker(ctx),taakId);if(taak is null)return Results.NotFound(new PluginMelding("Upgradetaak niet gevonden."));
    if(taak.Fase is "klaar" or "fout")return Results.Ok(new WensUpgradeStatus(taak.TaakId,taak.Fase,taak.Procent,taak.VorigeSpot,taak.NieuweSpot,taak.Melding));
    try
    {
        var status=await kern.GetAsync("download/"+Uri.EscapeDataString(taak.NzbId),ct);var fase=NullableString(status,"fase")??"downloaden";var procent=status.TryGetProperty("procent",out var p)&&p.TryGetInt32(out var n)?Math.Clamp(n,0,100):0;
        var melding=fase=="fout"?"De nieuwe versie kon niet volledig worden gedownload.":null;opslag.WerkUpgrade(taak,fase,procent,melding,fase=="klaar");
        return Results.Ok(new WensUpgradeStatus(taak.TaakId,fase,procent,taak.VorigeSpot,taak.NieuweSpot,melding));
    }
    catch(HttpRequestException){return Results.Json(new PluginMelding("De downloadstatus is tijdelijk niet beschikbaar."),WensenJson.Default.PluginMelding,statusCode:502);}
});
app.MapGet("/volgen/{wensId:long}",(long wensId,HttpContext ctx)=>opslag.Haal(Gebruiker(ctx),wensId) is not { Soort:"serie" }?Results.NotFound(new PluginMelding("Serie niet gevonden.")):Results.Ok(new WensVolgen(wensId,opslag.Volgt(wensId),opslag.Afleveringen(Gebruiker(ctx),wensId))));
app.MapPut("/volgen/{wensId:long}",(long wensId,WensVolgenWijziging wijziging,HttpContext ctx)=>wensId<=0?Results.BadRequest(new PluginMelding("Ongeldig wens-id.")):opslag.ZetVolgen(Gebruiker(ctx),wensId,wijziging.Aan)?Results.Ok(new WensVolgen(wensId,wijziging.Aan,opslag.Afleveringen(Gebruiker(ctx),wensId))):Results.NotFound(new PluginMelding("Serie niet gevonden.")));
app.MapGet("/titel/{soort}/{tmdbId:long}", async (string soort,long tmdbId,HttpContext ctx,CancellationToken ct) =>
{
    if(soort is not ("film" or "serie")||tmdbId<=0)return Results.BadRequest(new {melding="Ongeldig TMDB-id of soort."});
    TmdbTitelGegevens info;
    try
    {
        var json=await kern.GetAsync($"tmdb/{soort}/{tmdbId}",ct);
        info=json.Deserialize(WensenJson.Default.TmdbTitelGegevens)??throw new InvalidDataException("TMDB gaf geen titelgegevens.");
    }
    catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.Conflict){return Results.Json(new PluginMelding("Posters en een TMDB-sleutel zijn nodig voor de filmpagina."),WensenJson.Default.PluginMelding,statusCode:409);}
    catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.NotFound){return Results.NotFound(new {melding="Titel niet gevonden."});}
    catch(HttpRequestException){return Results.Json(new PluginMelding("TMDB is niet bereikbaar."),WensenJson.Default.PluginMelding,statusCode:502);}

    var wens=opslag.PerTmdb(Gebruiker(ctx),tmdbId,soort);
    List<SpotMatch> spots=[];
    try
    {
        var gevonden=await SpotsAsync(info.Titel,ct);
        spots=gevonden.Where(s=>wens is not null?WensMatch.Past(wens,s.Title):WensMatch.Past(s.Title,soort,info.Titel,info.Jaar))
            .OrderByDescending(s=>s.Date).Take(20).ToList();
    }
    catch(HttpRequestException) { }
    var dto=new WensTitelPagina(info.TmdbId,info.Soort,info.Titel,info.Jaar,info.Poster,info.Achtergrond,info.Omschrijving??"",
        info.ReleaseDatum,info.Duur,info.Genres,info.Regie,info.Leeftijd,info.Cijfer,info.ImdbId,info.Trailer,info.Cast,wens?.Id,
        spots.Select(s=>new WensSpot(s.Id,s.Title,s.Size,s.Date)).ToArray(),info.Cijfers??new(null,null,null));
    return Results.Ok(dto);
});
app.MapPost("/wensen", async (WensAanmaken w, HttpContext ctx, CancellationToken ct) =>
{
    long id;
    var nieuw=!opslag.Bestaat(Gebruiker(ctx),w);
    try { id=opslag.VoegToe(Gebruiker(ctx),w); }
    catch (ArgumentException e) { return Results.BadRequest(new { melding=e.Message }); }
    var wens=opslag.Haal(Gebruiker(ctx),id)!;
    try
    {
        var spots=await SpotsAsync(wens.Titel,ct);
        var hit=spots.FirstOrDefault(s=>WensMatch.Past(wens,s.Title));
        if(hit is not null&&await MeldGevondenAsync(wens,hit.Id,ct))await AutomatischeDownloadAsync(wens,hit,ct);
    }
    catch(HttpRequestException) { }
    var antwoord=opslag.Haal(Gebruiker(ctx),id);
    return nieuw?Results.Created($"/wensen/{id}",antwoord):Results.Ok(antwoord);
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
        if(wens.Soort=="serie"&&opslag.Volgt(wens.Id))
        {
            foreach(var spot in spots.Where(s=>s.Season is not null&&s.Episode is not null&&WensMatch.Past(wens,s.Title)))
            {
                if(!opslag.MarkeerAflevering(wens.Id,spot.Season!.Value,spot.Episode!.Value,spot.Id,spot.Title))continue;
                var melding=new PluginMeldingAanmaken(wens.GebruikerId,"wens-aflevering",$"{wens.Titel} S{spot.Season:00}E{spot.Episode:00} gevonden",spot.Title,"/spots/"+Uri.EscapeDataString(spot.Id),"gelukt",wens.Poster,$"wens:{wens.Id}:s{spot.Season}:e{spot.Episode}");
                var opgeslagen=await kern.PostAsync("meldingen",JsonSerializer.SerializeToElement(melding,WensenJson.Default.PluginMeldingAanmaken),ct);
                if(opgeslagen.TryGetProperty("id",out var meldingId))opslag.StelMeldingIn(wens.Id,spot.Season.Value,spot.Episode.Value,meldingId.GetInt64());
                await AutomatischeDownloadAsync(wens,spot,ct);
            }
            continue;
        }
        var hit=spots.FirstOrDefault(s=>WensMatch.Past(wens,s.Title));
        if(hit is not null&&await MeldGevondenAsync(wens,hit.Id,ct))await AutomatischeDownloadAsync(wens,hit,ct);
    }
    opslag.BewaarSync(spots.Count>0?spots.Max(s=>s.Date).UtcTicks:DateTimeOffset.UtcNow.UtcTicks);
});

app.MapGet("/health", (RequestDelegate)(c => c.Response.WriteAsync("ok")));
foreach(var taak in opslag.ActieveUpgrades()) _=VolgUpgradeAsync(taak,app.Lifetime.ApplicationStopping);
app.Run();

async Task<List<SpotMatch>> SpotsAsync(string? tekst,CancellationToken ct,DateTimeOffset? sinds=null)
{
    var q="spots?categorie=0&perPagina=200"+(tekst is null?"":"&tekst="+Uri.EscapeDataString(tekst))+(sinds is null?"":"&sinds="+Uri.EscapeDataString(sinds.Value.ToString("O")));
    var json=await kern.GetAsync(q,ct);
    if(!json.TryGetProperty("spots",out var rows)||rows.ValueKind!=JsonValueKind.Array)return [];
    return rows.EnumerateArray().Select(x=>{var titel=x.GetProperty("titel").GetString()??"";var release=ReleaseNaam.Lees(titel);return new SpotMatch(x.GetProperty("messageId").GetString()??"",titel,
        x.TryGetProperty("grootte",out var size)&&size.TryGetInt64(out var bytes)?bytes:0,x.GetProperty("datum").GetDateTimeOffset(),release.Jaar,release.Seizoen,release.Aflevering);}).ToList();
}

async Task<bool> MeldGevondenAsync(Wens wens,string spotId,CancellationToken ct)
{
    if(!opslag.MarkeerTreffer(wens.Id,spotId))return false;
    var m=new PluginMeldingAanmaken(wens.GebruikerId,"wens",$"{wens.Titel} gevonden","Er is een passende spot gevonden.","/spots/"+Uri.EscapeDataString(spotId),"gelukt",wens.Poster,"wens:"+wens.Id);
    await kern.PostAsync("meldingen",JsonSerializer.SerializeToElement(m,WensenJson.Default.PluginMeldingAanmaken),ct);
    return true;
}

async Task AutomatischeDownloadAsync(Wens wens,SpotMatch spot,CancellationToken ct)
{
    var voorkeur=opslag.Automatisch(wens.GebruikerId);if(!voorkeur.Aan)return;
    if(voorkeur.MinimumResolutie is { } minimum&&(!int.TryParse(new string((ReleaseNaam.Lees(spot.Title).Resolutie??"").TakeWhile(char.IsAsciiDigit).ToArray()),out var gevonden)||gevonden<minimum))return;
    try
    {
        var nzb=await kern.PostAsync("spots/"+Uri.EscapeDataString(spot.Id)+"/nzb",null,ct);
        if(!nzb.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.String)return;
        await kern.PostAsync("download/"+Uri.EscapeDataString(id.GetString()!)+"?alles=true",null,ct);
    }
    catch(HttpRequestException){app.Logger.LogError("Automatische download van wens {WensId} kon niet worden gestart.",wens.Id);}
}

async Task VolgUpgradeAsync(WensUpgrade taak,CancellationToken ct)
{
    while(!ct.IsCancellationRequested)
    {
        try
        {
            var status=await kern.GetAsync("download/"+Uri.EscapeDataString(taak.NzbId),ct);
            var fase=NullableString(status,"fase")??"downloaden";var procent=status.TryGetProperty("procent",out var p)&&p.TryGetInt32(out var n)?Math.Clamp(n,0,100):0;
            if(fase=="klaar"){opslag.WerkUpgrade(taak,"klaar",100,vervang:true);return;}
            if(fase=="fout"){opslag.WerkUpgrade(taak,"fout",procent,"De nieuwe versie kon niet volledig worden gedownload.");return;}
            opslag.WerkUpgrade(taak,fase,procent);
            await Task.Delay(TimeSpan.FromSeconds(3),ct);
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){return;}
        catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.NotFound){opslag.WerkUpgrade(taak,"fout",0,"De downloadtaak bestaat niet meer.");return;}
        catch(Exception e) when(e is HttpRequestException or InvalidDataException)
        {
            app.Logger.LogWarning("Status van upgradetaak {TaakId} tijdelijk niet beschikbaar ({Fouttype}).",taak.TaakId,e.GetType().Name);
            try{await Task.Delay(TimeSpan.FromSeconds(5),ct);}catch(OperationCanceledException){return;}
        }
    }
}

static string? NullableString(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
static int Resolutie(string titel)=>int.TryParse(new string((ReleaseNaam.Lees(titel).Resolutie??"").TakeWhile(char.IsAsciiDigit).ToArray()),out var n)?n:0;
sealed record SpotMatch(string Id,string Title,long Size,DateTimeOffset Date,int? Year,int? Season,int? Episode);
sealed record WensSpot(string MessageId,string Titel,long Grootte,DateTimeOffset Datum);
sealed record WensTitelPagina(long TmdbId,string Soort,string Titel,int? Jaar,string? Poster,string? Achtergrond,string Omschrijving,
    string? ReleaseDatum,int? Duur,string[] Genres,string[] Regie,string? Leeftijd,double? Cijfer,string? ImdbId,string? Trailer,
    IReadOnlyList<TmdbCastlid> Cast,long? WensId,IReadOnlyList<WensSpot> Spots,MdbListCijfers Cijfers);
sealed record WensVolgen(long WensId,bool Aan,IReadOnlyList<WensAflevering> Afleveringen);
sealed record WensVolgenWijziging(bool Aan);
sealed record WensUpgradeAanvraag(int MinimumResolutie);
sealed record WensUpgradeStatus(string TaakId,string Fase,int Procent,string? VorigeSpot,string? NieuweSpot,string? Melding);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Wens))]
[JsonSerializable(typeof(List<Wens>))]
[JsonSerializable(typeof(WensAanmaken))]
[JsonSerializable(typeof(ZoekTreffer))]
[JsonSerializable(typeof(ZoekAntwoord))]
[JsonSerializable(typeof(PluginMeldingAanmaken))]
[JsonSerializable(typeof(PluginMelding))]
[JsonSerializable(typeof(TmdbTitelGegevens))]
[JsonSerializable(typeof(TmdbCastlid))]
[JsonSerializable(typeof(MdbListCijfers))]
[JsonSerializable(typeof(WensTitelPagina))]
[JsonSerializable(typeof(WensSpot))]
[JsonSerializable(typeof(WensVolgen))][JsonSerializable(typeof(WensVolgenWijziging))][JsonSerializable(typeof(WensAflevering))]
[JsonSerializable(typeof(WensAutomatisch))]
[JsonSerializable(typeof(WensUpgradeAanvraag))]
[JsonSerializable(typeof(WensUpgradeStatus))]
internal sealed partial class WensenJson : JsonSerializerContext;
