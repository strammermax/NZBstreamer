using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Nzb;
using NZBstreamer.PluginSdk;

var builder=Plugin.Bouwer(args);
builder.Services.ConfigureHttpJsonOptions(o=>o.SerializerOptions.TypeInfoResolverChain.Insert(0,MuziekJson.Default));
var app=builder.Build().MetHealth();
var kern=app.Services.GetRequiredService<Kern>();
app.MapGet("/nummers/{id}",async (string id,CancellationToken ct)=>
{
    if(id.Length is 0 or > 200||id.Any(char.IsControl))return Results.BadRequest(new MuziekFout("Ongeldig release-id."));
    try
    {
        using var stream=new MemoryStream(await kern.GetBytesAsync($"nzb/{Uri.EscapeDataString(id)}/bestand",ct));
        var nzb=NzbParser.Lees(stream);
        var bestanden=nzb.Bestanden.Select((b,i)=>new Bestand(b.Bestandsnaam,b.TotaleGrootte,i)).ToList();
        var downloadNodig=bestanden.Any(b=>Regex.IsMatch(b.Naam,@"\.(7z|zip|cbz)$",RegexOptions.IgnoreCase));
        var fase=(string?)null;var procent=(int?)null;var gedownload=false;
        if(!downloadNodig&&bestanden.All(b=>!MuziekLijst.Audio(b.Naam))&&bestanden.Any(b=>Regex.IsMatch(b.Naam,@"\.(rar|r\d{2,3})$",RegexOptions.IgnoreCase)))
        {
            try
            {
                var inhoud=await kern.GetAsync($"nzb/{Uri.EscapeDataString(id)}/inhoud",ct);
                bestanden=inhoud.GetProperty("bestanden").EnumerateArray().Select(x=>new Bestand(x.GetProperty("naam").GetString()??"",x.TryGetProperty("grootte",out var n)&&n.ValueKind==JsonValueKind.Number?n.GetInt64():0)).ToList();
            }
            catch(HttpRequestException){downloadNodig=true;}
        }
        if(downloadNodig)
        {
            try
            {
                var status=await kern.GetAsync($"download/{Uri.EscapeDataString(id)}",ct);
                fase=status.GetProperty("fase").GetString();procent=status.GetProperty("procent").GetInt32();
                downloadNodig=fase!="klaar";gedownload=!downloadNodig;
            }
            catch(HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound){fase="wachten";}
            if(gedownload)bestanden=(await kern.GetAsync($"download/{Uri.EscapeDataString(id)}/bestanden",ct)).EnumerateArray().Select(x=>new Bestand(x.GetProperty("naam").GetString()??"",x.GetProperty("grootte").GetInt64(),x.GetProperty("nr").GetInt32())).ToList();
        }
        var streamInfo=await kern.PostAsync($"nzb/{Uri.EscapeDataString(id)}/streamadres",null,ct);
        var basis=streamInfo.GetProperty("url").GetString()??throw new InvalidDataException("Streamadres ontbreekt.");
        var nummers=MuziekLijst.Bouw(bestanden).Select((b,i)=>new Nummer(i+1,MuziekLijst.Schijf(b.Naam),b.Naam,MuziekLijst.Titel(b.Naam),null,null,b.Bytes,MuziekLijst.Afspeelbaar(b.Naam),gedownload&&b.Nr is { } nr?DownloadUrl(basis,nr):basis+(basis.Contains('?')?"&":"?")+"bestand="+Uri.EscapeDataString(b.Naam))).ToArray();
        var hoes=bestanden.FirstOrDefault(b=>MuziekLijst.Hoes(b.Naam));
        var hoesUrl=hoes is null?null:gedownload&&hoes.Nr is { } coverNr?DownloadUrl(basis,coverNr):basis+(basis.Contains('?')?"&":"?")+"bestand="+Uri.EscapeDataString(hoes.Naam);
        return Results.Ok(new Antwoord(nummers,hoesUrl,downloadNodig,fase,procent));
    }
    catch(HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound){return Results.NotFound(new MuziekFout("Release niet gevonden."));}
    catch(HttpRequestException){return Results.Json(new MuziekFout("Muziekgegevens zijn niet bereikbaar."),MuziekJson.Default.MuziekFout,statusCode:502);}
    catch(InvalidDataException){return Results.Json(new MuziekFout("De NZB is ongeldig."),MuziekJson.Default.MuziekFout,statusCode:422);}
});
app.MapPost("/download/{id}",async (string id,CancellationToken ct)=>
{
    try { var status=await kern.PostAsync($"download/{Uri.EscapeDataString(id)}?alles=true",null,ct);return Results.Json(status,MuziekJson.Default.JsonElement,statusCode:202); }
    catch(HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound){return Results.NotFound(new MuziekFout("Release niet gevonden."));}
    catch(HttpRequestException){return Results.Json(new MuziekFout("Download starten is niet gelukt."),MuziekJson.Default.MuziekFout,statusCode:502);}
});
app.Run();

static string DownloadUrl(string basis,int nr){var uri=new Uri(basis);return uri.GetLeftPart(UriPartial.Path)+"/download/"+nr+uri.Query;}

public sealed record Bestand(string Naam,long Bytes,int? Nr=null);
sealed record Nummer(int Nr,string? Schijf,string Bestand,string Titel,string? Artiest,int? DuurSec,long Bytes,bool Afspeelbaar,string Url);
sealed record Antwoord(IReadOnlyList<Nummer> Nummers,string? Hoes,bool DownloadNodig,string? Fase=null,int? Procent=null);
sealed record MuziekFout(string Melding);

public static partial class MuziekLijst
{
    private static readonly string[] Formaten=[".mp3",".flac",".m4a",".aac",".ogg",".opus",".wav"];
    private static readonly string[] BekendeAudio=[..Formaten,".wma",".aiff",".ape",".alac",".ac3",".dts"];
    public static bool Audio(string naam)=>BekendeAudio.Contains(Path.GetExtension(naam),StringComparer.OrdinalIgnoreCase);
    public static bool Afspeelbaar(string naam)=>Formaten.Contains(Path.GetExtension(naam),StringComparer.OrdinalIgnoreCase);
    public static bool Hoes(string naam)=>Path.GetFileName(naam) is var f&&(f.Equals("folder.jpg",StringComparison.OrdinalIgnoreCase)||f.Equals("cover.jpg",StringComparison.OrdinalIgnoreCase)||f.Equals("folder.png",StringComparison.OrdinalIgnoreCase)||f.Equals("cover.png",StringComparison.OrdinalIgnoreCase));
    public static string? Schijf(string naam)=>Regex.Match(naam,@"(?:^|[/\\])CD\s*(\d+)(?:[/\\]|$)",RegexOptions.IgnoreCase) is { Success:true } m?"CD "+m.Groups[1].Value:null;
    public static string Titel(string naam)=>Path.GetFileNameWithoutExtension(naam).Replace('_',' ').Replace('.',' ').Trim();
    public static IReadOnlyList<Bestand> Bouw(IEnumerable<Bestand> bestanden)=>bestanden.Where(b=>Audio(b.Naam)).OrderBy(b=>b.Naam,NatuurlijkeVergelijker.Instance).ToArray();
    private sealed class NatuurlijkeVergelijker:IComparer<string>
    {
        public static readonly NatuurlijkeVergelijker Instance=new();
        public int Compare(string? x,string? y)
        {
            var a=Regex.Split(x??"",@"(\d+)");var b=Regex.Split(y??"",@"(\d+)");
            for(var i=0;i<Math.Min(a.Length,b.Length);i++){var c=long.TryParse(a[i],out var na)&&long.TryParse(b[i],out var nb)?na.CompareTo(nb):StringComparer.OrdinalIgnoreCase.Compare(a[i],b[i]);if(c!=0)return c;}
            return a.Length.CompareTo(b.Length);
        }
    }
}
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Nummer))][JsonSerializable(typeof(Antwoord))][JsonSerializable(typeof(MuziekFout))][JsonSerializable(typeof(JsonElement))]
internal sealed partial class MuziekJson:JsonSerializerContext;
