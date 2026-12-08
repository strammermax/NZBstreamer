using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NZBstreamer.Core.Metadata;

public sealed record SteamSpelInfo(int AppId,string Naam,int? Score,int? Stemmen,string Url,IReadOnlyList<string> Screenshots);
public sealed class SteamApiFout(string melding,HttpStatusCode? status=null):Exception(melding){public HttpStatusCode? Status{get;}=status;}
public interface ISteamApi
{
    Task<SteamSpelInfo?> ZoekAsync(string titel,int? appId,string sleutel,CancellationToken ct=default);
}

/// <summary>Steam Web API app-list search with Steam Storefront details and review totals.</summary>
public sealed class SteamApi(string data, HttpClient? http=null):ISteamApi
{
    private readonly HttpClient client=http??new HttpClient{Timeout=TimeSpan.FromSeconds(15)};
    private readonly ConcurrentDictionary<int,(DateTime Tijd,SteamSpelInfo? Info)> cache=[];
    private List<App>? apps;private DateTime appsTijd;

    public async Task<SteamSpelInfo?> ZoekAsync(string titel,int? appId,string sleutel,CancellationToken ct=default)
    {
        if(string.IsNullOrWhiteSpace(sleutel))throw new SteamApiFout("Steam API-sleutel ontbreekt.",HttpStatusCode.Unauthorized);
        if(appId is <=0)throw new SteamApiFout("Ongeldig Steam AppID.",HttpStatusCode.BadRequest);
        var id=appId??await ZoekAppIdAsync(titel,sleutel,ct).ConfigureAwait(false);
        if(id is null)return null;
        if(cache.TryGetValue(id.Value,out var cached)&&DateTime.UtcNow-cached.Tijd<TimeSpan.FromHours(24))return cached.Info;
        var pad=Path.Combine(data,"cache","steam",$"{id.Value}.json");
        if(File.Exists(pad)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(pad)<TimeSpan.FromHours(24))
        {
            try{var saved=JsonSerializer.Deserialize(await File.ReadAllBytesAsync(pad,ct),SteamJson.Default.SteamSpelInfo);if(saved is not null){cache[id.Value]=(DateTime.UtcNow,saved);return saved;}}
            catch(JsonException){}
        }
        try
        {
            using var details=await client.GetAsync($"https://store.steampowered.com/api/appdetails/?appids={id.Value}&cc=nl&l=dutch",ct).ConfigureAwait(false);
            if(details.StatusCode==HttpStatusCode.NotFound){cache[id.Value]=(DateTime.UtcNow,null);return null;}
            if(!details.IsSuccessStatusCode)throw new SteamApiFout("Steam is niet bereikbaar.",details.StatusCode);
            using var doc=JsonDocument.Parse(await details.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            if(!doc.RootElement.TryGetProperty(id.Value.ToString(),out var wrapper)||!wrapper.TryGetProperty("success",out var ok)||!ok.GetBoolean()||!wrapper.TryGetProperty("data",out var info))return null;
            var naam=info.TryGetProperty("name",out var n)?n.GetString():null;if(string.IsNullOrWhiteSpace(naam))return null;
            var screenshots=info.TryGetProperty("screenshots",out var shot)&&shot.ValueKind==JsonValueKind.Array
                ?shot.EnumerateArray().Select(x=>x.TryGetProperty("path_full",out var p)?p.GetString():null).OfType<string>().Where(IsHttps).Distinct().Take(8).ToArray():[];
            var (score,votes)=await LeesReviewsAsync(id.Value,ct).ConfigureAwait(false);
            var result=new SteamSpelInfo(id.Value,naam,score,votes,$"https://store.steampowered.com/app/{id.Value}/",screenshots);
            Directory.CreateDirectory(Path.GetDirectoryName(pad)!);
            await File.WriteAllBytesAsync(pad,JsonSerializer.SerializeToUtf8Bytes(result,SteamJson.Default.SteamSpelInfo),ct).ConfigureAwait(false);
            cache[id.Value]=(DateTime.UtcNow,result);return result;
        }
        catch(SteamApiFout){throw;}
        catch(Exception e)when(e is HttpRequestException or JsonException or TaskCanceledException or IOException)
        {throw new SteamApiFout("Steam is niet bereikbaar.");}
    }

    private async Task<int?> ZoekAppIdAsync(string titel,string sleutel,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(titel)||titel.Length>200)return null;
        if(apps is null||DateTime.UtcNow-appsTijd>TimeSpan.FromDays(7))
        {
            var pad=Path.Combine(data,"cache","steam","apps.json");
            if(File.Exists(pad)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(pad)<TimeSpan.FromDays(7))
                try{apps=LeesApps(await File.ReadAllBytesAsync(pad,ct).ConfigureAwait(false));}catch(JsonException){}
            if(apps is null)
            {
                // This is the official Steam Web API. The user key is never returned to the browser or written to logs.
                var url="https://api.steampowered.com/ISteamApps/GetAppList/v2/?key="+Uri.EscapeDataString(sleutel);
                using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
                if(!response.IsSuccessStatusCode)throw new SteamApiFout("Steam-apps zoeken is niet beschikbaar.",response.StatusCode);
                if(response.Content.Headers.ContentLength is > (64L<<20))throw new SteamApiFout("Steam-apps antwoord is te groot.");
                var bytes=await LeesBegrensdAsync(response.Content,64<<20,ct).ConfigureAwait(false);
                apps=LeesApps(bytes);Directory.CreateDirectory(Path.GetDirectoryName(pad)!);await File.WriteAllBytesAsync(pad,bytes,ct).ConfigureAwait(false);
            }
            appsTijd=DateTime.UtcNow;
        }
        var wanted=Kaal(titel);var exact=apps.Where(a=>Kaal(a.Name)==wanted).OrderBy(a=>a.AppId).Take(2).ToArray();
        if(exact.Length==1)return exact[0].AppId;
        if(exact.Length>1)return null;
        var tokens=wanted.Split(' ',StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        return apps.Select(a=>(a.AppId,Score:a.Name.Length is >0 and <200?Kaal(a.Name).Split(' ',StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal).Intersect(tokens).Count()/(double)Math.Max(tokens.Count,1):0))
            .Where(x=>x.Score>=0.8).OrderByDescending(x=>x.Score).ThenBy(x=>x.AppId).Select(x=>(int?)x.AppId).FirstOrDefault();
    }
    private async Task<(int? Score,int? Votes)> LeesReviewsAsync(int id,CancellationToken ct)
    {
        using var r=await client.GetAsync($"https://store.steampowered.com/appreviews/{id}?json=1&num_per_page=0&language=all&purchase_type=all",ct).ConfigureAwait(false);
        if(!r.IsSuccessStatusCode)return(null,null);
        using var d=JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        if(!d.RootElement.TryGetProperty("query_summary",out var q)||!q.TryGetProperty("total_positive",out var p)||!q.TryGetProperty("total_negative",out var n))return(null,null);
        var pos=p.GetInt32();var neg=n.GetInt32();var total=pos+neg;return total==0?(null,null):((int)Math.Round(pos*100d/total),total);
    }
    private static List<App> LeesApps(byte[] json){using var d=JsonDocument.Parse(json);return d.RootElement.GetProperty("applist").GetProperty("apps").EnumerateArray().Select(x=>new App(x.GetProperty("appid").GetInt32(),x.GetProperty("name").GetString()??"")).Where(x=>x.Name.Length>0).ToList();}
    private static async Task<byte[]> LeesBegrensdAsync(HttpContent content,int max,CancellationToken ct){await using var s=await content.ReadAsStreamAsync(ct);using var m=new MemoryStream();var b=new byte[64*1024];int n;while((n=await s.ReadAsync(b,ct))>0){if(m.Length+n>max)throw new SteamApiFout("Steam-apps antwoord is te groot.");m.Write(b,0,n);}return m.ToArray();}
    private static string Kaal(string s)
    {
        var tekst=new string(s.ToLowerInvariant().Select(c=>char.IsLetterOrDigit(c)?c:' ').ToArray());
        return string.Join(' ',tekst.Split(' ',StringSplitOptions.RemoveEmptyEntries));
    }
    private static bool IsHttps(string s)=>Uri.TryCreate(s,UriKind.Absolute,out var u)&&u.Scheme==Uri.UriSchemeHttps;
    private sealed record App(int AppId,string Name);
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SteamSpelInfo))]
internal sealed partial class SteamJson:JsonSerializerContext;
