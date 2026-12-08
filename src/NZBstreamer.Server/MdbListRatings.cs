using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using NZBstreamer.Core.Metadata;

namespace NZBstreamer.Server;

/// <summary>MDBList scores cached for one day. The API key is only used in the outbound request.</summary>
public sealed class MdbListRatings : IDisposable
{
    private static readonly TimeSpan Cacheduur=TimeSpan.FromDays(1);
    private readonly string connectie;
    private readonly Func<string?> sleutel;
    private readonly HttpClient http;
    public MdbListRatings(string map,Func<string?> sleutel,HttpMessageHandler? handler=null)
    {
        this.sleutel=sleutel;http=handler is null?new HttpClient():new HttpClient(handler);http.Timeout=TimeSpan.FromSeconds(12);
        Directory.CreateDirectory(map);connectie=new SqliteConnectionStringBuilder{DataSource=Path.Combine(map,"mdblist.db"),Pooling=false}.ToString();
        using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="PRAGMA journal_mode=WAL; CREATE TABLE IF NOT EXISTS cijfers(soort TEXT NOT NULL,tmdb_id INTEGER NOT NULL,json TEXT NOT NULL,opgehaald INTEGER NOT NULL,PRIMARY KEY(soort,tmdb_id));";cmd.ExecuteNonQuery();
    }
    private SqliteConnection Open(){var c=new SqliteConnection(connectie);c.Open();return c;}

    public async Task<MdbListCijfers> LeesAsync(string soort,long tmdbId,CancellationToken ct=default)
    {
        if(soort is not("film" or "serie")||tmdbId<=0||string.IsNullOrWhiteSpace(sleutel()))return Leeg;
        if(LeesCache(soort,tmdbId) is { } cache)return cache;
        try
        {
            var type=soort=="serie"?"show":"movie";
            var url=$"https://api.mdblist.com/tmdb/{type}/{tmdbId}/?apikey={Uri.EscapeDataString(sleutel()!.Trim())}";
            using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if(response.StatusCode!=HttpStatusCode.OK)return Leeg;
            await using var stream=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var json=await JsonDocument.ParseAsync(stream,cancellationToken:ct).ConfigureAwait(false);
            var ratings=json.RootElement.TryGetProperty("ratings",out var r)&&r.ValueKind==JsonValueKind.Array?r:default;
            var result=Parse(ratings);
            BewaarCache(soort,tmdbId,result);
            return result;
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(Exception e) when(e is HttpRequestException or TaskCanceledException or JsonException or IOException){return Leeg;}
    }

    public async Task<bool> TestSleutelAsync(string? kandidaat,CancellationToken ct=default)
    {
        var key=string.IsNullOrWhiteSpace(kandidaat)?sleutel()?.Trim():kandidaat.Trim();
        if(string.IsNullOrEmpty(key))return false;
        try
        {
            using var response=await http.GetAsync($"https://api.mdblist.com/tmdb/movie/550/?apikey={Uri.EscapeDataString(key)}",ct).ConfigureAwait(false);
            return response.StatusCode==HttpStatusCode.OK;
        }
        catch(HttpRequestException){return false;}
        catch(TaskCanceledException) when(!ct.IsCancellationRequested){return false;}
    }

    internal static MdbListCijfers Parse(JsonElement ratings)
    {
        double? imdb=null,critici=null,publiek=null;
        if(ratings.ValueKind!=JsonValueKind.Array)return Leeg;
        foreach(var item in ratings.EnumerateArray())
        {
            var source=Text(item,"source")??Text(item,"name");if(source is null)continue;
            var normalized=source.Trim().ToLowerInvariant().Replace("_","").Replace("-","").Replace(" ","");
            var raw=Number(item,"value")??Number(item,"rating")??Number(item,"score");if(raw is null)continue;
            if(normalized=="imdb")imdb=ToImdb(raw.Value);
            else if(normalized is "tomatoes" or "rottentomatoes" or "tomato")critici=ToPercent(raw.Value);
            else if(normalized is "audience" or "tomatoesaudience" or "rottentomatoesaudience" or "tomatoaudience")publiek=ToPercent(raw.Value);
        }
        return new(imdb,critici,publiek);
    }
    private static string? Text(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
    private static double? Number(JsonElement e,string key)
    {
        if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty(key,out var v))return null;
        if(v.ValueKind==JsonValueKind.Number&&v.TryGetDouble(out var n)&&double.IsFinite(n))return n;
        if(v.ValueKind==JsonValueKind.String)
        {
            var s=v.GetString()!.Trim().TrimEnd('%').Trim();if(double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&double.IsFinite(n))return n;
        }
        return null;
    }
    private static double? ToImdb(double v){if(v>10)v/=10;return v is >=0 and <=10?Math.Round(v,1):null;}
    private static double? ToPercent(double v)=>v is >=0 and <=100?Math.Round(v,0):null;
    private static readonly MdbListCijfers Leeg=new(null,null,null);

    private MdbListCijfers? LeesCache(string soort,long id)
    {
        using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT json,opgehaald FROM cijfers WHERE soort=$s AND tmdb_id=$i";cmd.Parameters.AddWithValue("$s",soort);cmd.Parameters.AddWithValue("$i",id);using var r=cmd.ExecuteReader();
        if(!r.Read()||DateTimeOffset.UtcNow-DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(1))>=Cacheduur)return null;
        try{return JsonSerializer.Deserialize(r.GetString(0),CijfersJson.Default.MdbListCijfers);}catch(JsonException){return null;}
    }
    private void BewaarCache(string soort,long id,MdbListCijfers value)
    {
        var json=JsonSerializer.Serialize(value,CijfersJson.Default.MdbListCijfers);using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT OR REPLACE INTO cijfers(soort,tmdb_id,json,opgehaald) VALUES($s,$i,$j,$n)";cmd.Parameters.AddWithValue("$s",soort);cmd.Parameters.AddWithValue("$i",id);cmd.Parameters.AddWithValue("$j",json);cmd.Parameters.AddWithValue("$n",DateTimeOffset.UtcNow.ToUnixTimeSeconds());cmd.ExecuteNonQuery();
    }
    public void Dispose()=>http.Dispose();
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(MdbListCijfers))]
internal sealed partial class CijfersJson:JsonSerializerContext;
