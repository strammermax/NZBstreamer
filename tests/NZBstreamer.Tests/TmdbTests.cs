using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Metadata;

namespace NZBstreamer.Tests;

public class TmdbTests
{
    private string map = "";

    [SetUp] public void Maak() => map = Directory.CreateTempSubdirectory("tmdb").FullName;
    [TearDown] public void Ruim() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(map, true); } catch (IOException) { } }

    /// <summary>Nep-TMDB: geeft per pad een antwoord en onthoudt de verzoeken.</summary>
    private sealed class NepTmdb(Func<HttpRequestMessage, (HttpStatusCode, string)> antwoord) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Verzoeken { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Verzoeken.Add(r);
            var (s, body) = antwoord(r);
            return Task.FromResult(new HttpResponseMessage(s) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private const string Film = """
        {"id":634649,"title":"Spider-Man: No Way Home","release_date":"2021-12-15","overview":"Peter...","poster_path":"/p.jpg",
         "backdrop_path":"/a.jpg","vote_average":7.94,"vote_count":20000,"genres":[{"name":"Actie"},{"name":"Avontuur"}],
         "external_ids":{"imdb_id":"tt10872600"},
         "videos":{"results":[{"site":"YouTube","type":"Teaser","key":"teaser1","official":true},{"site":"Vimeo","type":"Trailer","key":"vimeo"},
          {"site":"YouTube","type":"Trailer","key":"fan","official":false},{"site":"YouTube","type":"Trailer","key":"echt-1_A","official":true}]}}
        """;

    private static (HttpStatusCode, string) Standaard(HttpRequestMessage r)
    {
        var pad = r.RequestUri!.AbsolutePath;
        if (pad.EndsWith("/search/movie")) return (HttpStatusCode.OK, """{"results":[{"id":634649}]}""");
        if (pad.EndsWith("/search/tv")) return (HttpStatusCode.OK, """{"results":[{"id":2}]}""");
        if (pad.EndsWith("/movie/634649")) return (HttpStatusCode.OK, Film);
        if (pad.EndsWith("/tv/2")) return (HttpStatusCode.OK, """{"id":2,"name":"Top Gear","first_air_date":"2002-10-20","genres":[]}""");
        return (HttpStatusCode.NotFound, "{}");
    }

    [Test]
    public async Task TestSleutel_GebruiktTijdelijkeWaardeZonderDieTerugTeGeven()
    {
        var nep = new NepTmdb(r => (HttpStatusCode.OK, "{}"));
        var tmdb = new Tmdb(map, () => "opgeslagen", () => "nl-NL", nep);

        await tmdb.TestAsync("tijdelijk-geheim");

        Assert.That(nep.Verzoeken.Single().RequestUri!.Query, Does.Contain("api_key=tijdelijk-geheim").And.Not.Contain("opgeslagen"));
    }

    [Test]
    public async Task Film_LeestAllesEnBewaartInCache()
    {
        var nep = new NepTmdb(Standaard);
        var tmdb = new Tmdb(map, () => "abc123", () => "nl-NL", nep);
        var info = await tmdb.ZoekAsync("Spider-Man.No.Way.Home.2021.2160p.WEB-DL.x265");
        Assert.Multiple(() =>
        {
            Assert.That(info!.Titel, Is.EqualTo("Spider-Man: No Way Home"));
            Assert.That(info.Jaar, Is.EqualTo(2021));
            Assert.That(info.ImdbId, Is.EqualTo("tt10872600"));
            Assert.That(info.Trailer, Is.EqualTo("https://www.youtube.com/watch?v=echt-1_A"));
            Assert.That(info.Poster, Is.EqualTo("https://image.tmdb.org/t/p/w342/p.jpg"));
            Assert.That(info.Achtergrond, Is.EqualTo("https://image.tmdb.org/t/p/w1280/a.jpg"));
            Assert.That(info.Waardering, Is.EqualTo(7.9));
            Assert.That(info.Genres, Is.EqualTo(new[] { "Actie", "Avontuur" }));
            Assert.That(nep.Verzoeken[0].RequestUri!.Query, Does.Contain("year=2021").And.Contain("api_key=abc123").And.Contain("language=nl-NL"));
        });
        var tel = nep.Verzoeken.Count;
        var weer = await new Tmdb(map, () => "abc123", () => "nl-NL", nep).ZoekAsync("Spider Man No Way Home 2021 1080p");
        Assert.That(nep.Verzoeken, Has.Count.EqualTo(tel), "tweede keer uit de cache");
        Assert.That(weer, Is.EqualTo(info).Using<FilmInfo>((a, b) => a.Titel == b.Titel && a.Poster == b.Poster && a.ImdbId == b.ImdbId
            && a.Jaar == b.Jaar && a.Waardering == b.Waardering && a.Genres.SequenceEqual(b.Genres) && a.Achtergrond == b.Achtergrond && a.Trailer == b.Trailer));
    }

    [Test]
    public async Task Extra_LeestCastEnBewaart()
    {
        var nep = new NepTmdb(_ => (HttpStatusCode.OK, """
            {"credits":{"crew":[{"job":"Producer","name":"P"},{"job":"Director","name":"Regisseur","profile_path":"/r.jpg"}],
              "cast":[{"id":1911934,"name":"Acteur","character":"Held"}]},
             "recommendations":{"results":[{"id":5,"title":"Vervolg","original_title":"Sequel","release_date":"2023-01-01","poster_path":"/v.jpg"},{"id":1,"title":"Zelf"}]},
             "similar":{"results":[{"id":5,"title":"Vervolg"}]}}
            """));
        var tmdb = new Tmdb(map, () => "abc", () => "nl-NL", nep);
        var info = new FilmInfo(1, "film", "Zelf", 2021, null, null, null, null, null, null, []);
        await tmdb.ExtraAsync(info);
        var extra = await tmdb.ExtraAsync(info);
        Assert.Multiple(() =>
        {
            Assert.That(nep.Verzoeken, Has.Count.EqualTo(1), "tweede keer uit de cache");
            Assert.That(extra.Regie.Single(), Is.EqualTo(new Persoon("Regisseur", "Regie", "https://image.tmdb.org/t/p/w185/r.jpg")));
            Assert.That(extra.Cast.Single(), Is.EqualTo(new Persoon("Acteur", "Held", null, 1911934)));
            Assert.That(extra.Verwant.Single().OrigineleTitel, Is.EqualTo("Sequel"));
            Assert.That(extra.Verwant.Single().Jaar, Is.EqualTo(2023));
        });
    }

    [Test]
    public async Task InEigenSpots_AlleenTitelsMetEenEigenSpot()
    {
        using var index = new NZBstreamer.Core.Spotnet.SpotIndex(map);
        NZBstreamer.Core.Spotnet.SpotKop Spot(string id, string titel) => new(id, titel, "", "p", 0, ["a9"], 1000, DateTimeOffset.UtcNow, 7, true, "S");
        await index.BewaarAsync("free.pt", 10, [Spot("1@s", "Sequel.2023.1080p.WEB-DL"), Spot("2@s", "Sequel Of The Dead 2023"), Spot("3@s", "Oud 1960 DVD")], []);
        var uit = Tmdb.InEigenSpots(
            [new Verwant(5, "Vervolg", "Sequel", 2023, "p.jpg", 7), new Verwant(6, "Oud", null, 2020, null, null), new Verwant(7, "Ontbreekt", null, null, null, null)], index);
        Assert.That(uit.Select(s => (s.MessageId, s.Titel)), Is.EqualTo(new[] { ("1@s", "Vervolg") }));
    }

    [Test]
    public async Task V4Token_GaatInKopNietInAdres()
    {
        var nep = new NepTmdb(Standaard);
        await new Tmdb(map, () => "eyJhbGciOi.x.y", () => "nl-NL", nep).ZoekAsync("Spider Man No Way Home 2021");
        Assert.That(nep.Verzoeken[0].Headers.Authorization!.Scheme, Is.EqualTo("Bearer"));
        Assert.That(nep.Verzoeken.All(r => !r.RequestUri!.Query.Contains("api_key")), Is.True);
    }

    [Test]
    public async Task Serie_ZoektOpTvZonderAflevering_EenCacheregelPerSerie()
    {
        var nep = new NepTmdb(Standaard);
        var tmdb = new Tmdb(map, () => "k", () => "nl-NL", nep);
        var a = await tmdb.ZoekAsync("Top.Gear.S01E02.720p");
        var tel = nep.Verzoeken.Count;
        await tmdb.ZoekAsync("Top Gear S05E07 1080p");
        Assert.Multiple(() =>
        {
            Assert.That(a!.Soort, Is.EqualTo("serie"));
            Assert.That(a.Jaar, Is.EqualTo(2002));
            Assert.That(nep.Verzoeken[0].RequestUri!.AbsolutePath, Does.EndWith("/search/tv"));
            Assert.That(nep.Verzoeken, Has.Count.EqualTo(tel));
        });
    }

    [Test]
    public async Task JaarKlopNiet_ProbeertZonderJaar()
    {
        var nep = new NepTmdb(r => r.RequestUri!.AbsolutePath.EndsWith("/search/movie") && r.RequestUri.Query.Contains("year=")
            ? (HttpStatusCode.OK, """{"results":[]}""") : Standaard(r));
        var info = await new Tmdb(map, () => "k", () => "nl-NL", nep).ZoekAsync("Spider Man No Way Home 2022");
        Assert.That(info?.TmdbId, Is.EqualTo(634649));
    }

    [Test]
    public async Task NietGevonden_WordtOnthouden()
    {
        var nep = new NepTmdb(_ => (HttpStatusCode.OK, """{"results":[]}"""));
        var tmdb = new Tmdb(map, () => "k", () => "nl-NL", nep);
        Assert.That(await tmdb.ZoekAsync("Bestaat Niet 1999"), Is.Null);
        var tel = nep.Verzoeken.Count;
        Assert.That(await tmdb.ZoekAsync("Bestaat Niet 1999"), Is.Null);
        Assert.That(nep.Verzoeken, Has.Count.EqualTo(tel));
    }

    [Test]
    public void FouteSleutel_GeeftTmdbFout401()
    {
        var tmdb = new Tmdb(map, () => "fout", () => "nl-NL", new NepTmdb(_ => (HttpStatusCode.Unauthorized, "{}")));
        var e = Assert.ThrowsAsync<TmdbFout>(() => tmdb.ZoekAsync("Iets 2020"));
        Assert.That(e!.Status, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Api_SleutelWordtNooitTeruggestuurd()
    {
        await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
        using var client = fabriek.CreateClient();
        var r = await client.PutAsJsonAsync("/api/instellingen/metadata", new { aan = true, taal = "en-US", sleutel = "geheim123", cijferSleutel = "geheim-mdblist" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var tekst = await client.GetStringAsync("/api/instellingen/metadata");
        Assert.That(tekst, Does.Contain("\"sleutelIngesteld\":true").And.Contain("\"cijferSleutelIngesteld\":true").And.Contain("en-US").And.Not.Contain("geheim123").And.Not.Contain("geheim-mdblist"));
        Assert.That(File.ReadAllText(Path.Combine(map,"secrets.json")),Does.Contain("geheim-mdblist"));
        // Zonder sleutel-veld blijft de sleutel staan; met "" gaat hij weg.
        await client.PutAsJsonAsync("/api/instellingen/metadata", new { aan = false, taal = "nl-NL" });
        var held=await client.GetStringAsync("/api/instellingen/metadata");
        Assert.That(held, Does.Contain("\"sleutelIngesteld\":true").And.Contain("\"cijferSleutelIngesteld\":true"));
        await client.PutAsJsonAsync("/api/instellingen/metadata", new { aan = true, taal = "nl-NL", sleutel = "" });
        Assert.That(await client.GetStringAsync("/api/instellingen/metadata"), Does.Contain("\"sleutelIngesteld\":false"));
        await client.PutAsJsonAsync("/api/instellingen/metadata", new { aan = true, taal = "nl-NL", sleutel = (string?)null, cijferSleutel = "" });
        Assert.That(await client.GetStringAsync("/api/instellingen/metadata"), Does.Contain("\"cijferSleutelIngesteld\":false"));
        Assert.That((await client.PutAsJsonAsync("/api/instellingen/metadata", new { aan = true, taal = "x; drop" })).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await client.PostAsJsonAsync("/api/spots/info", new { ids = new[] { "a@b" } })).StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
    }
}
