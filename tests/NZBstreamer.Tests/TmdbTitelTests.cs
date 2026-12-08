using System.Net;
using System.Text.Json;
using NZBstreamer.Core.Metadata;

namespace NZBstreamer.Tests;

public sealed class TmdbTitelTests
{
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> antwoord):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(antwoord(request));
    }
    private static HttpResponseMessage Json(string body,HttpStatusCode status=HttpStatusCode.OK)=>new(status){Content=new StringContent(body,System.Text.Encoding.UTF8,"application/json")};

    [Test]
    public async Task FilmLeestCastRegieCijferLeeftijdEnVolledigeAfbeeldingen()
    {
        var body=JsonSerializer.Serialize(new
        {
            id=550,title="Fight Club",release_date="1999-10-15",runtime=139,overview="Omschrijving",poster_path="/poster.jpg",backdrop_path="/backdrop.jpg",
            genres=new[]{new{name="Drama"}},vote_average=8.4,external_ids=new{imdb_id="tt0137523"},
            videos=new{results=new[]{new{site="YouTube",type="Trailer",official=true,key="abc_123"}}},
            credits=new{crew=new[]{new{name="Regisseur",job="Director"}},cast=Enumerable.Range(0,22).Select(i=>new{name=$"Acteur {i}",character=$"Rol {i}",order=i,profile_path=$"/p{i}.jpg"})},
            release_dates=new{results=new[]{new{iso_3166_1="US",release_dates=new[]{new{certification="R"}}}}}
        });
        var map=Directory.CreateTempSubdirectory("tmdb-titel-film-").FullName;
        try
        {
            var tmdb=new Tmdb(map,()=>"test-key",()=>"nl-NL",new Handler(_=>Json(body)));
            var info=await tmdb.TitelAsync("film",550);
            Assert.That(info,Is.Not.Null);Assert.That(info!.Titel,Is.EqualTo("Fight Club"));Assert.That(info.Duur,Is.EqualTo(139));
            Assert.That(info.Regie,Is.EqualTo(["Regisseur"]));Assert.That(info.Leeftijd,Is.EqualTo("R"));Assert.That(info.Cijfer,Is.EqualTo(8.4));
            Assert.That(info.ImdbId,Is.EqualTo("tt0137523"));Assert.That(info.Trailer,Is.EqualTo("https://www.youtube.com/watch?v=abc_123"));
            Assert.That(info.Cast,Has.Count.EqualTo(20));Assert.That(info.Cast[0].Foto,Is.EqualTo("https://image.tmdb.org/t/p/w185/p0.jpg"));
            Assert.That(info.Poster,Is.EqualTo("https://image.tmdb.org/t/p/w500/poster.jpg"));
        }
        finally{Directory.Delete(map,true);}
    }

    [Test]
    public async Task SerieVraagtEngelseOmschrijvingAlsVertalingLeegIs()
    {
        var calls=0;var map=Directory.CreateTempSubdirectory("tmdb-titel-serie-").FullName;
        try
        {
            var tmdb=new Tmdb(map,()=>"test-key",()=>"nl-NL",new Handler(req=>
            {
                calls++;
                var english=req.RequestUri!.Query.Contains("language=en-US",StringComparison.Ordinal);
                var body=english?"""{"id":42,"name":"Example","first_air_date":"2020-01-02","overview":"English overview","created_by":[{"name":"Maker"}],"episode_run_time":[47],"genres":[{"name":"Drama"}],"content_ratings":{"results":[{"iso_3166_1":"NL","rating":"12"}]},"credits":{"cast":[]}}"""
                    :"""{"id":42,"name":"Example","first_air_date":"2020-01-02","overview":"","created_by":[{"name":"Maker"}],"episode_run_time":[47],"genres":[{"name":"Drama"}],"content_ratings":{"results":[{"iso_3166_1":"NL","rating":"12"}]},"credits":{"cast":[]}}""";
                return Json(body);
            }));
            var info=await tmdb.TitelAsync("serie",42);
            Assert.That(info!.Omschrijving,Is.EqualTo("English overview"));Assert.That(info.Regie,Is.EqualTo(["Maker"]));
            Assert.That(info.Duur,Is.EqualTo(47));Assert.That(info.Leeftijd,Is.EqualTo("12"));Assert.That(info.Cast,Is.Empty);Assert.That(calls,Is.EqualTo(2));
        }
        finally{Directory.Delete(map,true);}
    }

    [Test]
    public async Task OntbrekendeVeldenEnApiFoutenWordenBeheerstAfgehandeld()
    {
        var map=Directory.CreateTempSubdirectory("tmdb-titel-leeg-").FullName;
        try
        {
            var tmdb=new Tmdb(map,()=>"test-key",()=>"en-US",new Handler(_=>Json("""{"id":9,"title":"No extras"}""")));
            var info=await tmdb.TitelAsync("film",9);
            Assert.That(info!.Genres,Is.Empty);Assert.That(info.Cast,Is.Empty);Assert.That(info.Regie,Is.Empty);Assert.That(info.Duur,Is.Null);
            Assert.That(info.Poster,Is.Null);Assert.That(info.Omschrijving,Is.Empty);
            var notFound=new Tmdb(Directory.CreateTempSubdirectory("tmdb-titel-404-").FullName,()=>"key",()=>"en",new Handler(_=>Json("{}",HttpStatusCode.NotFound)));
            Assert.That(async()=>await notFound.TitelAsync("film",88),Throws.TypeOf<TmdbFout>().With.Property(nameof(TmdbFout.Status)).EqualTo(HttpStatusCode.NotFound));
            var noKey=new Tmdb(Directory.CreateTempSubdirectory("tmdb-titel-nokey-").FullName,()=>null,()=>"en");
            Assert.That(async()=>await noKey.TitelAsync("film",1),Throws.TypeOf<TmdbFout>().With.Property(nameof(TmdbFout.Status)).EqualTo(HttpStatusCode.Unauthorized));
        }
        finally{Directory.Delete(map,true);}
    }
}
