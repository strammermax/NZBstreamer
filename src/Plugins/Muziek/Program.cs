using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Net;
using System.Diagnostics;
using NZBstreamer.Core.Downloaden;
using TagLib;
using NZBstreamer.Core.Nzb;
using NZBstreamer.PluginSdk;

var builder=Plugin.Bouwer(args);
builder.Services.ConfigureHttpJsonOptions(o=>o.SerializerOptions.TypeInfoResolverChain.Insert(0,MuziekJson.Default));
var app=builder.Build().MetHealth();
var kern=app.Services.GetRequiredService<Kern>();
var http=new HttpClient { Timeout=TimeSpan.FromSeconds(4) };
var ffmpeg=new Lazy<string?>(()=>Programma.Zoek(["ffmpeg"],[]));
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
        var nummers=new List<Nummer>();
        foreach(var (b,i) in MuziekLijst.Bouw(bestanden).Select((b,i)=>(b,i)))
        {
            var url=gedownload&&b.Nr is { } nr?DownloadUrl(basis,nr):basis+(basis.Contains('?')?"&":"?")+"bestand="+Uri.EscapeDataString(b.Naam);
            var meta=MuziekMetadata.Lees(http,url,MuziekLijst.Titel(b.Naam),b.Naam);
            var afspeelbaar=MuziekLijst.Afspeelbaar(b.Naam)||ffmpeg.Value is not null;
            var afspeelUrl=MuziekLijst.Afspeelbaar(b.Naam)?url:$"/api/plugin/muziek/audio/{Uri.EscapeDataString(id)}?bestand={Uri.EscapeDataString(b.Naam)}";
            nummers.Add(new Nummer(i+1,MuziekLijst.Schijf(b.Naam),b.Naam,meta.Titel,meta.Artiest,meta.DuurSec,b.Bytes,afspeelbaar,afspeelUrl,meta.Album,meta.Jaar));
        }
        var hoes=bestanden.FirstOrDefault(b=>MuziekLijst.Hoes(b.Naam));
        var hoesUrl=hoes is null?null:gedownload&&hoes.Nr is { } coverNr?DownloadUrl(basis,coverNr):basis+(basis.Contains('?')?"&":"?")+"bestand="+Uri.EscapeDataString(hoes.Naam);
        return Results.Ok(new Antwoord(nummers,hoesUrl,downloadNodig,fase,procent));
    }
    catch(HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound){return Results.NotFound(new MuziekFout("Release niet gevonden."));}
    catch(HttpRequestException){return Results.Json(new MuziekFout("Muziekgegevens zijn niet bereikbaar."),MuziekJson.Default.MuziekFout,statusCode:502);}
    catch(InvalidDataException){return Results.Json(new MuziekFout("De NZB is ongeldig."),MuziekJson.Default.MuziekFout,statusCode:422);}
});
app.MapGet("/audio/{id}", async (string id,string? bestand,HttpContext ctx,CancellationToken ct)=>
{
    if(id.Length is 0 or > 200||id.Any(char.IsControl)||string.IsNullOrWhiteSpace(bestand)||bestand.Length>500||!MuziekLijst.Audio(bestand)||MuziekLijst.Afspeelbaar(bestand))return Results.BadRequest(new MuziekFout("Ongeldig audiobestand."));
    if(ffmpeg.Value is not { } exe)return Results.StatusCode(501);
    try
    {
        var streamInfo=await kern.PostAsync($"nzb/{Uri.EscapeDataString(id)}/streamadres",null,ct);
        var basis=streamInfo.GetProperty("url").GetString()??throw new InvalidDataException("Streamadres ontbreekt.");
        var bron=basis+(basis.Contains('?')?"&":"?")+"bestand="+Uri.EscapeDataString(bestand);
        return Results.Stream(async uitvoer=>
        {
            var start=new ProcessStartInfo(exe){RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
            foreach(var arg in new[]{"-hide_banner","-loglevel","error","-nostdin","-i",bron,"-vn","-ac","2","-c:a","libopus","-b:a","128k","-f","ogg","pipe:1"})start.ArgumentList.Add(arg);
            using var p=Process.Start(start)??throw new IOException("Kan ffmpeg niet starten.");
            var fout=p.StandardError.ReadToEndAsync(ct);
            try
            {
                await p.StandardOutput.BaseStream.CopyToAsync(uitvoer,ct);
                await p.WaitForExitAsync(ct);
                await fout;
                if(p.ExitCode!=0)throw new IOException("Audio omzetten is mislukt.");
            }
            finally{if(!p.HasExited)try{p.Kill(entireProcessTree:true);}catch(InvalidOperationException){}}
        },"audio/ogg");
    }
    catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.NotFound){return Results.NotFound(new MuziekFout("Release niet gevonden."));}
    catch(HttpRequestException){return Results.Json(new MuziekFout("De audiostream kon niet worden geopend."),MuziekJson.Default.MuziekFout,statusCode:502);}
    catch(InvalidDataException){return Results.Json(new MuziekFout("De audiostream is ongeldig."),MuziekJson.Default.MuziekFout,statusCode:502);}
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
sealed record Nummer(int Nr,string? Schijf,string Bestand,string Titel,string? Artiest,int? DuurSec,long Bytes,bool Afspeelbaar,string Url,string? Album,int? Jaar);
sealed record Antwoord(IReadOnlyList<Nummer> Nummers,string? Hoes,bool DownloadNodig,string? Fase=null,int? Procent=null);
sealed record MuziekFout(string Melding);

public static partial class MuziekLijst
{
    private static readonly string[] Formaten=[".mp3",".flac",".m4a",".aac",".ogg",".opus"];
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

public sealed record MuziekTags(string Titel,string? Artiest,int? DuurSec,string? Album,int? Jaar);
public static class MuziekMetadata
{
 public static MuziekTags Lees(HttpClient http,string url,string fallback,string bestandsnaam="track.mp3")
 {
  try
  {
    using var stream=new BereikStream(http,url);
    using var file=TagLib.File.Create(new StreamBestand(bestandsnaam,stream),ReadStyle.Average);
    var tag=file.Tag;var t=tag.Title?.Trim();
    return new MuziekTags(string.IsNullOrWhiteSpace(t)?fallback:t,tag.FirstPerformer,file.Properties.Duration.TotalSeconds>0?(int)Math.Round(file.Properties.Duration.TotalSeconds):null,tag.Album,tag.Year>0?(int)tag.Year:null);
  }
  catch(Exception)
  { return new MuziekTags(fallback,null,null,null,null); }
 }
}

sealed class StreamBestand(string naam,Stream stream):TagLib.File.IFileAbstraction
{
    public string Name { get; }=naam;
    public Stream ReadStream=>stream;
    public Stream WriteStream=>throw new NotSupportedException();
    public void CloseStream(Stream s)=>s.Dispose();
}

sealed class BereikStream(HttpClient http,string adres):Stream
{
    const int Blok=64*1024; readonly Dictionary<long,byte[]> cache=[]; long? lengte; long positie;
    public override bool CanRead=>true; public override bool CanSeek=>true; public override bool CanWrite=>false;
    public override long Length { get { ZorgLengte();return lengte!.Value; } }
    public override long Position { get=>positie;set=>Seek(value,SeekOrigin.Begin); }
    void ZorgLengte(){if(lengte is not null)return;_ = Haal(0,0);if(lengte is null)throw new IOException("Bereikgrootte ontbreekt.");}
    byte[] Haal(long start,long eind)
    {
        using var req=new HttpRequestMessage(HttpMethod.Get,adres);req.Headers.Range=new System.Net.Http.Headers.RangeHeaderValue(start,eind);
        using var res=http.Send(req);if(res.StatusCode!=HttpStatusCode.PartialContent)throw new IOException("De streamserver ondersteunt geen bytebereiken.");
        lengte=res.Content.Headers.ContentRange?.Length??lengte;return res.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
    }
    public override int Read(byte[] buffer,int offset,int count)
    {
        ZorgLengte();if(positie>=lengte)return 0;var gelezen=0;
        while(count>0&&positie<lengte)
        {
            var blokNr=positie/Blok;var start=blokNr*Blok;
            if(!cache.TryGetValue(blokNr,out var data)){data=Haal(start,Math.Min(lengte!.Value-1,start+Blok-1));cache[blokNr]=data;}
            var inBlok=(int)(positie-start);var n=Math.Min(count,data.Length-inBlok);if(n<=0)break;
            Array.Copy(data,inBlok,buffer,offset,n);positie+=n;offset+=n;count-=n;gelezen+=n;
        }
        return gelezen;
    }
    public override long Seek(long offset,SeekOrigin origin){positie=origin switch{SeekOrigin.Begin=>offset,SeekOrigin.Current=>positie+offset,SeekOrigin.End=>Length+offset,_=>throw new ArgumentOutOfRangeException(nameof(origin))};if(positie<0)throw new IOException("Ongeldige positie.");return positie;}
    public override void Flush(){} public override void SetLength(long value)=>throw new NotSupportedException(); public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
}
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Nummer))][JsonSerializable(typeof(Antwoord))][JsonSerializable(typeof(MuziekFout))][JsonSerializable(typeof(JsonElement))]
internal sealed partial class MuziekJson:JsonSerializerContext;
