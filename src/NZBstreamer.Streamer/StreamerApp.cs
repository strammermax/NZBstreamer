using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NZBstreamer.Core.Metadata;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Spotnet;
using NZBstreamer.Core.Streamen;
using NZBstreamer.PluginSdk;

namespace NZBstreamer.Streamer;

public sealed record StreamerInstellingen(IReadOnlyDictionary<string,string> Waarden)
{
    public string Lees(string sleutel)=>Waarden.TryGetValue(sleutel,out var v)?v:"";
    public string Map=>Lees("map").Trim();
    public string ServerAdres=>Lees("serverAdres").Trim().TrimEnd('/');
}
public sealed record StreamerAntwoord(bool Ok,string Melding,int? Aantal=null);

public interface IStreamerSpeler
{
    string AdresSleutel { get; }
    bool VernieuwZonderAdres => false;
    Task TestAsync(StreamerInstellingen instellingen,CancellationToken ct);
    Task VernieuwAsync(StreamerInstellingen instellingen,CancellationToken ct);
}

/// <summary>Dezelfde item-, route-, actie- en gebeurtenisafhandeling voor alle mediaspelers.</summary>
public sealed class StreamerApp
{
    private readonly WebApplication app;
    private readonly Kern kern;
    private readonly StreamerOpslag opslag;
    private readonly IStreamerSpeler speler;
    private readonly ILogger logger;

    private StreamerApp(WebApplication app,Kern kern,IStreamerSpeler speler)
    { this.app=app;this.kern=kern;this.speler=speler;opslag=new StreamerOpslag(kern.DataMap);logger=app.Logger; }

    public static async Task StartAsync(WebApplication app,Kern kern,IStreamerSpeler speler)
    {
        var host=new StreamerApp(app,kern,speler);host.KoppelRoutes();await host.NeemBibliotheekOverAsync(CancellationToken.None);
    }

    private void KoppelRoutes()
    {
        app.MapGet("/items",(RequestDelegate)(ctx=>SchrijfJsonAsync(ctx,opslag.Lijst(),StreamerJson.Default.IReadOnlyListStreamerItem)));
        app.MapDelete("/items/{id}",(RequestDelegate)(async ctx=>
        {
            var id=ctx.Request.RouteValues["id"]?.ToString()??"";var ct=ctx.RequestAborted;
            if(opslag.Item(id) is null){ctx.Response.StatusCode=404;return;}
            try { await kern.DeleteAsync($"nzb/{Uri.EscapeDataString(id)}/streamadres",ct); }
            catch(Exception e) when(e is HttpRequestException or InvalidOperationException){logger.LogError(e,"Kon streamadres van item niet intrekken {NzbId}",id);await SchrijfJsonAsync(ctx,new StreamerAntwoord(false,"Streamadres intrekken is mislukt."),StreamerJson.Default.StreamerAntwoord,502);return;}
            if(!opslag.Verwijder(id)){ctx.Response.StatusCode=404;return;}
            await VernieuwAlsIngesteldAsync(ct);ctx.Response.StatusCode=204;
        }));
        app.MapPost("/herstellen",(RequestDelegate)(async ctx=>
        {
            var ct=ctx.RequestAborted;var items=opslag.Lijst(); if(items.Count==0){await SchrijfJsonAsync(ctx,new StreamerAntwoord(true,"Geen items om te herstellen.",0),StreamerJson.Default.StreamerAntwoord);return;}
            try
            {
                foreach(var item in items)
                {
                    await kern.DeleteAsync($"nzb/{Uri.EscapeDataString(item.NzbId)}/streamadres",ct);
                    var adres=await StreamAdresAsync(item.NzbId,ct);opslag.VernieuwAdres(item.NzbId,adres);
                }
                await VernieuwAlsIngesteldAsync(ct);
                await SchrijfJsonAsync(ctx,new StreamerAntwoord(true,"Streamadressen hersteld.",items.Count),StreamerJson.Default.StreamerAntwoord);
            }
            catch(Exception e) when(e is HttpRequestException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {logger.LogError(e,"Herstellen van streamer-items mislukt");await SchrijfJsonAsync(ctx,new StreamerAntwoord(false,"Herstellen is mislukt."),StreamerJson.Default.StreamerAntwoord,502);}
        }));
        app.MapPost("/test",(RequestDelegate)(async ctx=>
        {
            var ct=ctx.RequestAborted;
            try { var instellingen=await InstellingenAsync(ct);Valideer(instellingen);await speler.TestAsync(instellingen,ct);await SchrijfJsonAsync(ctx,new StreamerAntwoord(true,"Verbonden."),StreamerJson.Default.StreamerAntwoord); }
            catch(Exception e) when(e is HttpRequestException or InvalidOperationException or TaskCanceledException or UriFormatException)
            {logger.LogError(e,"Testverbinding met mediaspeler mislukt");await SchrijfJsonAsync(ctx,new StreamerAntwoord(false,"Verbinding met mediaspeler mislukt."),StreamerJson.Default.StreamerAntwoord,502);}
        }));
        app.MapActie("toevoeg",VoegToeVanActieAsync);
        app.MapActie("toevoeg-nzb",VoegToeVanActieAsync);
        app.MapGebeurtenis(async (soort,_,ct)=>{if(soort=="spots-nieuw")await ScanNieuweSpotsAsync(ct);});
    }

    private static async Task SchrijfJsonAsync<T>(HttpContext ctx,T waarde,JsonTypeInfo<T> info,int status=200)
    {ctx.Response.StatusCode=status;ctx.Response.ContentType="application/json; charset=utf-8";await JsonSerializer.SerializeAsync(ctx.Response.Body,waarde,info,ctx.RequestAborted);}

    private async Task<PluginActieResult> VoegToeVanActieAsync(ActieVerzoek vraag,CancellationToken ct)
    {
        try
        {
            var instellingen=await InstellingenAsync(ct);Valideer(instellingen);
            var id=vraag.NzbId;var releaseNaam="";var titel="";string? groep=null;FilmInfo? info=null;
            if(!string.IsNullOrWhiteSpace(vraag.MessageId))
            {
                var messageId=Uri.EscapeDataString(vraag.MessageId);
                var spot=await kern.GetAsync("spots/"+messageId,ct);
                titel=LeesString(spot,"titel");groep=LeesString(spot,"groep");releaseNaam=titel;
                var nzb=await kern.PostAsync("spots/"+messageId+"/nzb",ct:ct);id=LeesString(nzb,"id");releaseNaam=LeesString(nzb,"naam") is {Length:>0} n?n:releaseNaam;
                try { var meta=await kern.GetAsync("spots/"+messageId+"/metadata",ct);if(meta.ValueKind==JsonValueKind.Object)info=meta.Deserialize(StreamerJson.Default.FilmInfo); }
                catch(Exception e) when(e is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException){logger.LogWarning(e,"Metadata ophalen voor spot mislukt {MessageId}",vraag.MessageId);}
            }
            else if(string.IsNullOrWhiteSpace(id)||!NzbOpslag.GeldigId(id))return new("De NZB ontbreekt of is ongeldig.",400);
            if(string.IsNullOrWhiteSpace(id))return new("NZB ophalen is mislukt.",502);
            if(string.IsNullOrWhiteSpace(releaseNaam))releaseNaam=await NaamUitNzbAsync(id,ct);
            var adres=await StreamAdresAsync(id,ct);
            opslag.VoegToe(instellingen.Map,adres,id,releaseNaam,titel.Length>0?titel:ReleaseNaam.Lees(releaseNaam).Titel,info,groep,false);
            await VernieuwAlsIngesteldAsync(ct);
            return new("Toegevoegd aan de bibliotheek.");
        }
        catch(Exception e) when(e is HttpRequestException or InvalidOperationException or IOException or UnauthorizedAccessException or JsonException or TaskCanceledException or NzbFout)
        {logger.LogError(e,"Toevoegen van streamer-item mislukt");return new("Toevoegen aan de bibliotheek is mislukt.",502);}
    }

    private async Task ScanNieuweSpotsAsync(CancellationToken ct)
    {
        try
        {
            var instellingen=await InstellingenAsync(ct);if(string.IsNullOrWhiteSpace(instellingen.Map))return;
            var nu=DateTimeOffset.UtcNow;var sinds=opslag.LaatsteScan??nu.AddDays(-1);
            var antwoord=await kern.GetAsync($"spots?pagina=1&perPagina=200&sinds={Uri.EscapeDataString(sinds.ToString("O"))}",ct);
            if(antwoord.ValueKind!=JsonValueKind.Object||!antwoord.TryGetProperty("spots",out var spots)||spots.ValueKind!=JsonValueKind.Array)return;
            var toegevoegd=false;
            foreach(var spot in spots.EnumerateArray())
            {
                var groep=LeesString(spot,"groep");var messageId=LeesString(spot,"messageId");
                if(string.IsNullOrWhiteSpace(messageId)||string.IsNullOrWhiteSpace(groep)||opslag.HeeftGroep(groep))continue;
                var best=await kern.GetAsync("spots/beste?groep="+Uri.EscapeDataString(groep),ct);
                var besteId=LeesString(best,"messageId");if(string.IsNullOrWhiteSpace(besteId))continue;
                var bestSpot=await kern.GetAsync("spots/"+Uri.EscapeDataString(besteId),ct);
                var title=LeesString(bestSpot,"titel");var nzb=await kern.PostAsync("spots/"+Uri.EscapeDataString(besteId)+"/nzb",ct:ct);
                var nzbId=LeesString(nzb,"id");var release=LeesString(nzb,"naam");if(string.IsNullOrWhiteSpace(nzbId)||string.IsNullOrWhiteSpace(release))continue;
                FilmInfo? info=null;
                try { var meta=await kern.GetAsync("spots/"+Uri.EscapeDataString(besteId)+"/metadata",ct);if(meta.ValueKind==JsonValueKind.Object)info=meta.Deserialize(StreamerJson.Default.FilmInfo); }
                catch(Exception e) when(e is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException){logger.LogWarning(e,"Metadata ophalen voor nieuwe spot mislukt {MessageId}",besteId);}
                var url=await StreamAdresAsync(nzbId,ct);
                opslag.VoegToe(instellingen.Map,url,nzbId,release,title.Length>0?title:ReleaseNaam.Lees(release).Titel,info,groep,true);
                logger.LogInformation("Automatisch item toegevoegd aan {Streamer}: {NzbId}",kern.Id,nzbId);
                toegevoegd=true;
            }
            opslag.BewaarScan(nu);
            if(toegevoegd)await VernieuwAlsIngesteldAsync(ct);
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(Exception e) when(e is HttpRequestException or InvalidOperationException or IOException or UnauthorizedAccessException or JsonException or TaskCanceledException or NzbFout)
        {logger.LogError(e,"Automatisch toevoegen van nieuwe spots mislukt");}
    }

    private async Task NeemBibliotheekOverAsync(CancellationToken ct)
    {
        if(opslag.BezigMetOvernemen)return;
        var instellingen=await InstellingenAsync(ct);if(string.IsNullOrWhiteSpace(instellingen.Map))return;
        try
        {
            var oud=await kern.GetAsync("bibliotheek",ct);
            if(oud.ValueKind==JsonValueKind.Array)
                foreach(var item in oud.EnumerateArray())
                {
                    var id=LeesString(item,"nzbId");var path=LeesString(item,"pad");var title=LeesString(item,"titel");
                    if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(path)||opslag.Heeft(id))continue;
                    var address=await StreamAdresAsync(id,ct);
                    opslag.VoegToeOpPad(instellingen.Map,address,id,path,title,LeesString(item,"groep"),false);
                }
            opslag.MarkeerOvergenomen();
        }
        catch(Exception e) when(e is HttpRequestException or InvalidOperationException or IOException or UnauthorizedAccessException or JsonException)
        {logger.LogError(e,"Overnemen van de ingebouwde bibliotheek mislukt");}
    }

    private async Task<StreamerInstellingen> InstellingenAsync(CancellationToken ct)
    {
        var raw=await kern.InstellingenAsync(ct);var values=raw.ToDictionary(x=>x.Key,x=>x.Value.ValueKind==JsonValueKind.String?x.Value.GetString()??"":x.Value.ToString(),StringComparer.Ordinal);
        return new StreamerInstellingen(values);
    }
    private static void Valideer(StreamerInstellingen i)
    {
        if(string.IsNullOrWhiteSpace(i.Map))throw new InvalidOperationException("Stel de bibliotheekmap in.");
        if(!Uri.TryCreate(i.ServerAdres,UriKind.Absolute,out var server)||server.Scheme is not("http" or "https"))throw new InvalidOperationException("Stel een geldig serveradres in.");
    }
    private async Task<string> StreamAdresAsync(string id,CancellationToken ct)
    {var a=await kern.PostAsync("nzb/"+Uri.EscapeDataString(id)+"/streamadres",ct:ct);return LeesString(a,"url") is {Length:>0} url?url:throw new InvalidOperationException("Kern gaf geen streamadres terug.");}
    private async Task<string> NaamUitNzbAsync(string id,CancellationToken ct)
    {var b=await kern.GetBytesAsync("nzb/"+Uri.EscapeDataString(id)+"/bestand",ct);var n=NzbParser.Lees(new MemoryStream(b));return NzbOpslag.KiesVideo(n)?.Bestandsnaam??n.Bestanden.FirstOrDefault()?.Bestandsnaam??id;}
    private async Task VernieuwAlsIngesteldAsync(CancellationToken ct)
    {var i=await InstellingenAsync(ct);if(speler.VernieuwZonderAdres||!string.IsNullOrWhiteSpace(i.Lees(speler.AdresSleutel)))try{await speler.VernieuwAsync(i,ct);}catch(Exception e)when(e is HttpRequestException or InvalidOperationException or TaskCanceledException or IOException or UnauthorizedAccessException){logger.LogError(e,"Verversen van mediaspeler mislukt");}}
    private static string LeesString(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(StreamerItem))]
[JsonSerializable(typeof(IReadOnlyList<StreamerItem>))]
[JsonSerializable(typeof(StreamerAntwoord))]
[JsonSerializable(typeof(FilmInfo))]
internal sealed partial class StreamerJson:JsonSerializerContext;
