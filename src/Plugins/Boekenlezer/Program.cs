using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Rar;
using NZBstreamer.PluginSdk;
using NZBstreamer.Plugins.Boekenlezer;

const long MaxPagina=24L*1024*1024;
const long MaxArchief=512L*1024*1024;
var builder=Plugin.Bouwer(args);
builder.Services.ConfigureHttpJsonOptions(o=>o.SerializerOptions.TypeInfoResolverChain.Insert(0,BoekenJson.Default));
var app=builder.Build().MetHealth();
var kern=app.Services.GetRequiredService<Kern>();
app.MapGet("/boeken/{id}",async (string id,CancellationToken ct)=>
{
    if(!GeldigId(id))return Results.BadRequest(new BoekFout("Ongeldig download-id."));
    try
    {
        JsonElement status;
        try{status=await kern.GetAsync($"download/{Uri.EscapeDataString(id)}",ct);}
        catch(HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound){status=await kern.PostAsync($"download/{Uri.EscapeDataString(id)}?alles=true",null,ct);}
        var fase=status.GetProperty("fase").GetString()??"wachten";var procent=status.GetProperty("procent").GetInt32();
        if(fase!="klaar")return Results.Json(new BoekenAntwoord(fase,procent,[]),BoekenJson.Default.BoekenAntwoord,statusCode:202);
        var bestanden=await kern.GetAsync($"download/{Uri.EscapeDataString(id)}/bestanden",ct);
        var boeken=new List<BoekInfo>();
        foreach(var item in bestanden.EnumerateArray())
        {
            var naam=item.GetProperty("naam").GetString()??"";if(naam.Contains("sample",StringComparison.OrdinalIgnoreCase)||!Soort(naam,out var soort))continue;
            var nr=item.GetProperty("nr").GetInt32();var bytes=item.GetProperty("grootte").GetInt64();var paginas=(int?)null;
            if(soort=="cbr")
            {
                try{paginas=(await PaginasAsync(id,nr,ct)).Count;}
                catch(Exception e) when(e is InvalidDataException or NotSupportedException or HttpRequestException or RarWachtwoordNodig){paginas=null;}
            }
            boeken.Add(new(nr,naam,soort,bytes,paginas));
        }
        return Results.Ok(new BoekenAntwoord(fase,procent,boeken.OrderBy(b=>b.Naam,StringComparer.OrdinalIgnoreCase).ToArray()));
    }
    catch(HttpRequestException){return Results.Json(new BoekFout("Download kon niet worden opgehaald."),BoekenJson.Default.BoekFout,statusCode:502);}
});

app.MapGet("/boek/{id}/{nr:int}/pagina/{pagina:int}",async (string id,int nr,int pagina,CancellationToken ct)=>
{
    if(!GeldigId(id)||nr<0||pagina<0)return Results.NotFound();
    try
    {
        var item=(await PaginasAsync(id,nr,ct)).ElementAtOrDefault(pagina);if(item is null)return Results.NotFound();
        using var volume=new MemoryStream(item.ArchiefBytes,writable:false);
        await using var van=RarStream.Open(item.ArchiefItem,[volume],null);
        if(item.ArchiefItem.Grootte>MaxPagina)return Results.StatusCode(413);
        using var ms=new MemoryStream((int)item.ArchiefItem.Grootte);await van.CopyToAsync(ms,ct);
        var bytes=ms.ToArray();var mime=BoekHulp.AfbeeldingMime(bytes);return mime is null?Results.UnprocessableEntity(new BoekFout("Ongeldige afbeeldingskop.")):Results.Bytes(bytes,mime);
    }
    catch(HttpRequestException e) when(e.StatusCode==System.Net.HttpStatusCode.NotFound){return Results.NotFound();}
    catch(Exception e) when(e is InvalidDataException or NotSupportedException or RarWachtwoordNodig){return Results.Conflict(new BoekFout("Deze CBR-pagina kan niet worden uitgepakt."));}
    catch(OperationCanceledException) when(!ct.IsCancellationRequested){return Results.StatusCode(408);}
});
app.Run();

static bool GeldigId(string id)=>id.Length is >0 and <=200&&id.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
static bool Soort(string naam,out string soort){soort=Path.GetExtension(naam).ToLowerInvariant() switch{".pdf"=>"pdf",".cbr"=>"cbr",".cbz"=>"cbz",_=>""};return soort.Length>0;}
async Task<List<PaginaInfo>> PaginasAsync(string id,int nr,CancellationToken ct)
{
    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(15));ct=timeout.Token;
    var bytes=await kern.GetBytesAsync($"download/{Uri.EscapeDataString(id)}/bestand/{nr}",ct);
    if(bytes.LongLength>MaxArchief)throw new InvalidDataException("CBR is te groot.");
    using var stream=new MemoryStream(bytes,writable:false);var inhoud=await RarArchief.LeesAsync([stream],ct);
    var namen=BoekHulp.SorteerPaginaNamen(inhoud.Items.Where(i=>!i.Versleuteld&&Path.GetExtension(i.Naam).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp").Select(i=>i.Naam));
    var byName=inhoud.Items.Where(i=>!i.Versleuteld).GroupBy(i=>i.Naam,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);
    var afbeeldingen=namen.Select(n=>byName[n]).ToList();
    return afbeeldingen.Select(i=>new PaginaInfo(i,bytes)).ToList();
}
sealed record BoekInfo(int Id,string Naam,string Soort,long Bytes,int? Paginas);
sealed record BoekenAntwoord(string Fase,int Procent,IReadOnlyList<BoekInfo> Boeken);
sealed record BoekFout(string Melding);
sealed record PaginaInfo(RarItem ArchiefItem,byte[] ArchiefBytes);
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(BoekInfo))][JsonSerializable(typeof(List<BoekInfo>))][JsonSerializable(typeof(BoekenAntwoord))][JsonSerializable(typeof(BoekFout))]
internal sealed partial class BoekenJson:JsonSerializerContext;
