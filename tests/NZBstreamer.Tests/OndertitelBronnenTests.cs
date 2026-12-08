extern alias ondertitels;
using System.IO.Compression;
using System.Net;
using System.Text;
using ondertitels::NZBstreamer.Plugins.Ondertitels;

namespace NZBstreamer.Tests;

public class OndertitelBronnenTests
{
    private sealed class Nep(Func<string, HttpResponseMessage> antwoord) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Vragen { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) { lock (Vragen) Vragen.Add(r); return Task.FromResult(antwoord(r.RequestUri!.ToString())); }
    }

    private static HttpResponseMessage Json(string j) => new(HttpStatusCode.OK) { Content = new StringContent(j, Encoding.UTF8, "application/json") };

    private static byte[] Zip(params string[] namen)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var n in namen)
            {
                using var s = z.CreateEntry(n).Open();
                s.Write(Encoding.UTF8.GetBytes($"1\n00:00:01,000 --> 00:00:02,000\n{n}\n"));
            }
        return ms.ToArray();
    }

    private string map = "";
    [SetUp] public void Maak() => map = Directory.CreateTempSubdirectory("bron").FullName;
    [TearDown] public void Ruim() => Directory.Delete(map, true);

    [Test]
    public async Task Subdl_ZoektEnHaaltDeJuisteAfleveringUitDeZip()
    {
        var nep = new Nep(u => u.StartsWith("https://api.subdl.com")
            ? Json("""{"subtitles":[{"url":"/subtitle/1-2.zip","release_name":"Show.S02E05","language":"NL"},{"url":"https://kwaad.example/x","release_name":"x","language":"NL"}]}""")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Zip("Show.S02E04.srt", "Show.S02E05.srt")) });
        var bron = new Subdl(new HttpClient(nep), map, () => "geheim");
        var lijst = await bron.ZoekAsync(new Zoekvraag("Show", Seizoen: 2, Aflevering: 5, TmdbId: 7), ["nl"]);
        Assert.That(lijst, Has.Count.EqualTo(1), "vreemd adres valt af");
        Assert.That(lijst[0].Taal, Is.EqualTo("nl"));
        Assert.That(await bron.HaalAsync(lijst[0].Id), Does.Contain("Show.S02E05.srt"));
        Assert.That(nep.Vragen[^1].RequestUri!.ToString(), Is.EqualTo("https://dl.subdl.com/subtitle/1-2.zip"), "geen sleutel bij het downloaden");
        var kwaad = "sd:::" + Convert.ToBase64String("@kwaad.example/x"u8.ToArray()).TrimEnd('=');
        Assert.That(await bron.HaalAsync(kwaad), Is.Null);
    }

    [Test]
    public async Task SubSource_AlleenBijPreciesEenFilm_SleutelInKop()
    {
        var films = """{"success":true,"data":[{"movieId":9,"title":"De Film","releaseYear":2020},{"movieId":10,"title":"Andere","releaseYear":2020}]}""";
        var nep = new Nep(u => u.Contains("movies/search") ? Json(films)
            : Json("""{"success":true,"data":[{"subtitleId":3,"language":"dutch","releaseInfo":["De.Film.2020.WEB-X"]},{"subtitleId":4,"language":"dutch","foreignParts":true}]}"""));
        var lijst = await new SubSource(new HttpClient(nep), map, () => "geheim").ZoekAsync(new Zoekvraag("De Film", 2020), ["nl"]);
        Assert.That(lijst.Select(g => g.Id), Is.EqualTo(new[] { "ss:3::" }));
        Assert.That(nep.Vragen.All(v => v.Headers.GetValues("X-API-Key").Single() == "geheim" && !v.RequestUri!.ToString().Contains("geheim")), Is.True);
    }

    [Test]
    public async Task Bazarr_KoppeltFilmOpImdbHaaltCuesViaApiEnStuurtGeenPadNaarBrowser()
    {
        const string pad = "/media/Film.nl.srt";
        var nep = new Nep(u => u.Contains("/api/movies?")
            ? Json("""{"data":[{"imdbId":"tt123","title":"Film","year":"2020","radarrId":4,"subtitles":[{"code2":"nl","forced":false,"hi":true,"path":"/media/Film.nl.srt"},{"code2":"nl","forced":true,"path":"/media/forced.srt"},{"code2":"en","forced":false,"path":"/media/en.srt"}]}]}""")
            : Json("""{"data":[{"index":1,"content":"Hallo uit Bazarr","start":{"total_seconds":1,"microseconds":250000},"end":{"total_seconds":2,"microseconds":500000}}]}"""));
        var bron = new Bazarr(new HttpClient(nep), map, () => "http://bazarr:6767", () => "api-geheim", () => true);

        var lijst = await bron.ZoekAsync(new Zoekvraag("Film", 2020, ImdbId: "tt123"), ["nl-NL"]);
        Assert.That(lijst, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(lijst[0].Bron, Is.EqualTo("Bazarr"));
            Assert.That(lijst[0].Taal, Is.EqualTo("nl"));
            Assert.That(lijst[0].Slechthorend, Is.True);
            Assert.That(lijst[0].Id, Does.StartWith("bz:").And.Not.Contain("media"));
        });
        var vtt = await bron.HaalAsync(lijst[0].Id);
        Assert.That(vtt, Does.Contain("WEBVTT").And.Contain("00:00:01.250 --> 00:00:02.500").And.Contain("Hallo uit Bazarr"));
        Assert.That(nep.Vragen[^1].RequestUri!.Query, Does.Contain(Uri.EscapeDataString(pad)));
        Assert.That(nep.Vragen.All(v => v.Headers.GetValues("X-API-KEY").Single() == "api-geheim"), Is.True);
        var aantal = nep.Vragen.Count;
        Assert.That(await bron.HaalAsync("bz:" + Guid.NewGuid().ToString("N")), Is.Null);
        Assert.That(nep.Vragen, Has.Count.EqualTo(aantal), "een zelfgemaakt id kan geen Bazarr-pad opvragen");
    }

    [Test]
    public async Task Bazarr_KiestAlleenGevraagdeAfleveringViaTvdbEnSonarrSeriesId()
    {
        var nep = new Nep(u => u.Contains("/api/series?")
            ? Json("""{"data":[{"tvdbId":77,"sonarrSeriesId":42,"imdbId":"tt77","title":"Serie","year":"2024"}]}""")
            : u.Contains("/api/episodes?")
                ? Json("""{"data":[{"season":2,"episode":3,"subtitles":[{"code2":"nl","path":"/tv/wrong.srt"}]},{"season":2,"episode":4,"subtitles":[{"code2":"nl","path":"/tv/right.srt"}]}]}""")
                : Json("""{"data":[{"index":1,"content":"episode","start":{"total_seconds":0,"microseconds":0},"end":{"total_seconds":1,"microseconds":0}},{"index":2,"content":""}]}"""));
        var bron = new Bazarr(new HttpClient(nep), map, () => "http://bazarr:6767", () => "geheim", () => true);
        var gevonden = await bron.ZoekAsync(new Zoekvraag("Serie", Seizoen: 2, Aflevering: 4, TvdbId: 77), ["nl"]);
        Assert.That(gevonden, Has.Count.EqualTo(1));
        Assert.That(nep.Vragen[1].RequestUri!.Query, Does.Contain("seriesid%5B%5D=42"));
        await bron.HaalAsync(gevonden[0].Id);
        Assert.That(nep.Vragen[^1].RequestUri!.Query, Does.Contain(Uri.EscapeDataString("/tv/right.srt")));
    }

    [Test]
    public async Task BazarrWordtStilOvergeslagenZonderAanOfSleutel()
    {
        var nep = new Nep(_ => throw new AssertionException("Oningestelde Bazarr mag geen HTTP-aanvraag doen."));
        var uit = await new Bazarr(new HttpClient(nep), map, () => "http://bazarr:6767", () => "", () => true)
            .ZoekAsync(new Zoekvraag("Film", ImdbId: "tt1"), ["nl"]);
        Assert.That(uit, Is.Empty);
        Assert.That(nep.Vragen, Is.Empty);
    }

    private sealed class Vaste(string code, bool ingesteld, Func<List<Gevonden>> zoek) : IBron
    {
        public string Code => code;
        public string Voorvoegsel => code + ":";
        public bool Ingesteld => ingesteld;
        public Task<List<Gevonden>> ZoekAsync(Zoekvraag v, IReadOnlyList<string> talen, CancellationToken ct = default) => Task.FromResult(zoek());
        public Task<string?> HaalAsync(string id, CancellationToken ct = default) => Task.FromResult<string?>(code);
    }

    [Test]
    public async Task Zoeker_VolgordeVanBronnen_EnEenKapotteBronStoortNiet()
    {
        Gevonden G(string id, int score = 0) => new(id, "nl", id, 0, id, Score: score);
        var z = new Zoeker([
            new Vaste("a", true, () => [G("a:1")]),
            new Vaste("b", true, () => [G("b:1"), G("b:2", 3)]),
            new Vaste("c", true, () => throw new BronFout("stuk")),
            new Vaste("d", false, () => [G("d:1")]),
        ]);
        var lijst = await z.ZoekAsync(new Zoekvraag("x"), ["nl"], ["b", "a"]);
        Assert.That(lijst.Select(g => g.Id), Is.EqualTo(new[] { "b:2", "b:1", "a:1" }));
        Assert.That(await z.HaalAsync("b:2"), Is.EqualTo("b"));
        Assert.That(await z.HaalAsync("onbekend"), Is.Null);
        Assert.ThrowsAsync<BronFout>(() => new Zoeker([new Vaste("c", true, () => throw new BronFout("stuk"))]).ZoekAsync(new("x"), ["nl"], []));
        Assert.That(Assert.ThrowsAsync<BronFout>(() => new Zoeker([]).ZoekAsync(new("x"), ["nl"], []))!.Status, Is.EqualTo(503));
    }
}
