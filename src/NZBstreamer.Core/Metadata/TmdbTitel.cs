using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NZBstreamer.Core.Metadata;

public sealed record TmdbCastlid(string Naam, string? Rol, string? Foto);
public sealed record MdbListCijfers(double? Imdb, double? Critici, double? Publiek);
public sealed record TmdbTitelGegevens(long TmdbId, string Soort, string Titel, int? Jaar, string? Poster,
    string? Achtergrond, string? Omschrijving, string? ReleaseDatum, int? Duur, string[] Genres, string[] Regie,
    string? Leeftijd, double? Cijfer, string? ImdbId, string? Trailer, IReadOnlyList<TmdbCastlid> Cast,
    MdbListCijfers? Cijfers = null);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(TmdbTitelGegevens))]
[JsonSerializable(typeof(TmdbCastlid))]
internal sealed partial class TmdbDetailJson : JsonSerializerContext;

public sealed partial class Tmdb
{
    private static readonly TimeSpan DetailRetentie = TimeSpan.FromDays(30);

    /// <summary>Volledige metadata voor een TMDB-film of serie; de TMDB-sleutel blijft in de server.</summary>
    public async Task<TmdbTitelGegevens?> TitelAsync(string soort, long id, CancellationToken ct = default)
    {
        if (soort is not ("film" or "serie") || id <= 0) throw new ArgumentException("Ongeldig TMDB-id of soort.");
        if(!Ingesteld)throw new TmdbFout(System.Net.HttpStatusCode.Unauthorized,"Geen TMDB-sleutel ingesteld.");
        var taalCode=taal(); var cacheSleutel=$"{soort}|{id}|{taalCode}|1";
        if(LeesDetailCache(cacheSleutel) is { } cache)return cache;
        var pad=soort=="film"?"movie":"tv";
        var extra=soort=="film"?"credits,external_ids,videos,release_dates":"credits,external_ids,videos,content_ratings";
        using var doc=await HaalAsync($"{pad}/{id}",[("language",taalCode),("append_to_response",extra),("include_video_language",taalCode.Split('-')[0]+",en,null")],ct);
        var resultaat=LeesTitel(doc.RootElement,soort);
        if(string.IsNullOrWhiteSpace(resultaat.Omschrijving))
        {
            using var engels=await HaalAsync($"{pad}/{id}",[("language","en-US"),("append_to_response",extra),("include_video_language","en,null")],ct);
            if(LeesTitel(engels.RootElement,soort).Omschrijving is { Length: > 0 } overview) resultaat=resultaat with { Omschrijving=overview };
        }
        BewaarDetailCache(cacheSleutel,resultaat);
        return resultaat;
    }

    private static TmdbTitelGegevens LeesTitel(JsonElement e,string soort)
    {
        static JsonElement Child(JsonElement obj,string name)=>obj.ValueKind==JsonValueKind.Object&&obj.TryGetProperty(name,out var v)?v:default;
        static string? S(JsonElement obj,string name){var v=Child(obj,name);return v.ValueKind==JsonValueKind.String&&v.GetString() is {Length:>0} s?s:null;}
        static string? BeeldUrl(string? p,string size)=>p is null?null:"https://image.tmdb.org/t/p/"+size+p;
        var series=soort=="serie"; var date=S(e,series?"first_air_date":"release_date");
        int? year=date is {Length:>=4}&&int.TryParse(date.AsSpan(0,4),CultureInfo.InvariantCulture,out var y)?y:null;
        var genres=Child(e,"genres");var genresOut=genres.ValueKind==JsonValueKind.Array?genres.EnumerateArray().Select(g=>S(g,"name")).OfType<string>().ToArray():[];
        var makers=new List<string>();
        if(series)
        { var created=Child(e,"created_by");if(created.ValueKind==JsonValueKind.Array)makers.AddRange(created.EnumerateArray().Select(g=>S(g,"name")).OfType<string>()); }
        else
        { var crew=Child(Child(e,"credits"),"crew");if(crew.ValueKind==JsonValueKind.Array)makers.AddRange(crew.EnumerateArray().Where(g=>S(g,"job")=="Director").Select(g=>S(g,"name")).OfType<string>()); }
        var cast=Child(Child(e,"credits"),"cast");
        var castOut=cast.ValueKind==JsonValueKind.Array?cast.EnumerateArray().OrderBy(g=>Child(g,"order").ValueKind==JsonValueKind.Number?Child(g,"order").GetInt32():int.MaxValue).Take(20)
            .Select(g=>new TmdbCastlid(S(g,"name")??"",S(g,"character"),BeeldUrl(S(g,"profile_path"),"w185"))).ToArray():[];
        var imdb=S(Child(e,"external_ids"),"imdb_id");
        double? rating=Child(e,"vote_average").ValueKind==JsonValueKind.Number&&Child(e,"vote_average").TryGetDouble(out var score)&&score>0?Math.Round(score,1):null;
        int? runtime=series
            ? Child(e,"episode_run_time").ValueKind==JsonValueKind.Array&&Child(e,"episode_run_time").GetArrayLength()>0&&Child(e,"episode_run_time")[0].TryGetInt32(out var ep)?ep:null
            : Child(e,"runtime").ValueKind==JsonValueKind.Number&&Child(e,"runtime").TryGetInt32(out var movie)?movie:null;
        var age=Leeftijd(e,series);
        return new(e.GetProperty("id").GetInt64(),soort,S(e,series?"name":"title")??"",year,
            BeeldUrl(S(e,"poster_path"),"w500"),BeeldUrl(S(e,"backdrop_path"),"w1280"),S(e,"overview")??"",date,runtime,
            genresOut,makers.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),age,rating,string.IsNullOrEmpty(imdb)?null:imdb,Trailer(e),castOut);
    }

    private static string? Leeftijd(JsonElement e,bool serie)
    {
        string? Find(JsonElement list,string land,string veld)
        {
            if(list.ValueKind!=JsonValueKind.Array)return null;
            foreach(var item in list.EnumerateArray())if(S(item,"iso_3166_1")==land)
            {
                var rows=Child(item,veld);if(rows.ValueKind!=JsonValueKind.Array)continue;
                foreach(var r in rows.EnumerateArray())if(S(r,"certification") is {Length:>0} c)return c;
            }
            return null;
        }
        static JsonElement Child(JsonElement obj,string n)=>obj.ValueKind==JsonValueKind.Object&&obj.TryGetProperty(n,out var v)?v:default;
        static string? S(JsonElement obj,string n){var v=Child(obj,n);return v.ValueKind==JsonValueKind.String?v.GetString():null;}
        if(serie)
        {
            var results=Child(Child(e,"content_ratings"),"results");
            foreach(var land in new[]{"NL","GB","US"})
                if(results.ValueKind==JsonValueKind.Array&&results.EnumerateArray().FirstOrDefault(x=>S(x,"iso_3166_1")==land) is var row&&row.ValueKind==JsonValueKind.Object&&S(row,"rating") is {Length:>0} r)return r;
            return null;
        }
        var releases=Child(Child(e,"release_dates"),"results");
        return Find(releases,"NL","release_dates")??Find(releases,"GB","release_dates")??Find(releases,"US","release_dates");
    }

    private TmdbTitelGegevens? LeesDetailCache(string key)
    {
        using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT json,opgehaald FROM tmdb_detail WHERE sleutel=$k";cmd.Parameters.AddWithValue("$k",key);using var r=cmd.ExecuteReader();
        if(!r.Read()||DateTimeOffset.UtcNow-DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(1))>=DetailRetentie)return null;
        try{return JsonSerializer.Deserialize(r.GetString(0),TmdbDetailJson.Default.TmdbTitelGegevens);}catch(JsonException){return null;}
    }
    private void BewaarDetailCache(string key,TmdbTitelGegevens value)
    {
        var json=JsonSerializer.Serialize(value with {Cijfers=null},TmdbDetailJson.Default.TmdbTitelGegevens);
        lock(schrijven){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT OR REPLACE INTO tmdb_detail(sleutel,json,opgehaald) VALUES($k,$j,$n)";cmd.Parameters.AddWithValue("$k",key);cmd.Parameters.AddWithValue("$j",json);cmd.Parameters.AddWithValue("$n",DateTimeOffset.UtcNow.ToUnixTimeSeconds());cmd.ExecuteNonQuery();}
    }
}
