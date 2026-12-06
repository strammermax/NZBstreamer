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
