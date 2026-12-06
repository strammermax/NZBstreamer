extern alias ondertitels;
using System.Net;
using System.Text;
using ondertitels::NZBstreamer.Plugins.Ondertitels;

namespace NZBstreamer.Tests;

public class OpenSubtitlesTests
{
    private sealed class Nep(Func<HttpRequestMessage, HttpResponseMessage> antwoord) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Vragen { get; } = [];
        public List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Vragen.Add(r);
            Bodies.Add(r.Content is null ? "" : await r.Content.ReadAsStringAsync(ct));
            return antwoord(r);
        }
    }

    private static HttpResponseMessage Json(string j, HttpStatusCode s = HttpStatusCode.OK) => new(s) { Content = new StringContent(j, Encoding.UTF8, "application/json") };

    private const string Zoek = """
        {"data":[
          {"attributes":{"language":"en","release":"Film.2020.1080p","download_count":900,"files":[{"file_id":11,"file_name":"a.srt"}]}},
          {"attributes":{"language":"nl","release":"Film.2020.NL","download_count":5,"files":[{"file_id":22,"file_name":"b.srt"}]}}
        ]}
        """;

    private string map = "";
    [SetUp] public void Maak() => map = Directory.CreateTempSubdirectory("os").FullName;
    [TearDown] public void Ruim() => Directory.Delete(map, true);

    [Test]
    public async Task Zoeken_VoorkeurstaalEerst_SleutelInKop_EnCache()
    {
        var nep = new Nep(_ => Json(Zoek));
        var os = new OpenSubtitles(new HttpClient(nep), map, () => "geheim123");
        var lijst = await os.ZoekAsync(new Zoekvraag("Film", 2020), ["nl", "en"]);
        Assert.Multiple(() =>
        {
            Assert.That(lijst.Select(g => g.Id), Is.EqualTo(new[] { "os:22", "os:11" }), "nl eerst, ondanks minder downloads");
            var v = nep.Vragen.Single();
            Assert.That(v.Headers.GetValues("Api-Key").Single(), Is.EqualTo("geheim123"));
            Assert.That(v.RequestUri!.Query, Is.EqualTo("?languages=en,nl&query=film&type=movie&year=2020"), "gesorteerd, sleutel niet in de URL");
        });
        await os.ZoekAsync(new Zoekvraag("Film", 2020), ["nl", "en"]);
        Assert.That(nep.Vragen, Has.Count.EqualTo(1), "tweede keer uit de cache");
    }

    [Test]
    public async Task Serie_ZoektOpSeizoenEnAflevering()
    {
        var nep = new Nep(_ => Json("""{"data":[]}"""));
        var lijst = await new OpenSubtitles(new HttpClient(nep), map, () => "k").ZoekAsync(new Zoekvraag("Show", 2019, 2, 5, "tt0012345"), ["nl"]);
        Assert.That(lijst, Is.Empty);
        Assert.That(nep.Vragen.Single().RequestUri!.Query, Is.EqualTo("?episode_number=5&languages=nl&parent_imdb_id=12345&season_number=2&type=episode"));
    }

    [Test]
    public void ZonderSleutel_OfGeweigerd_GeeftDuidelijkeFout()
    {
        var zonder = new OpenSubtitles(new HttpClient(new Nep(_ => Json("{}"))), map, () => null);
        Assert.That(Assert.ThrowsAsync<BronFout>(() => zonder.ZoekAsync(new("x"), ["nl"]))!.Status, Is.EqualTo(503));
        var fout = new OpenSubtitles(new HttpClient(new Nep(_ => Json("{}", HttpStatusCode.Unauthorized))), map, () => "k");
        Assert.That(Assert.ThrowsAsync<BronFout>(() => fout.ZoekAsync(new("x"), ["nl"]))!.Message, Does.Contain("weigert"));
        var limiet = new OpenSubtitles(new HttpClient(new Nep(_ => Json("{}", HttpStatusCode.TooManyRequests))), map, () => "k");
        Assert.That(Assert.ThrowsAsync<BronFout>(() => limiet.ZoekAsync(new("x"), ["nl"]))!.Status, Is.EqualTo(429));
    }

    [Test]
    public async Task Ophalen_ViaLink_AlsVtt_EnGecached()
    {
        var nep = new Nep(r => r.Method == HttpMethod.Post
            ? Json("""{"link":"https://dl.example/x.srt","remaining":4}""")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.Latin1.GetBytes("1\r\n00:00:01,000 --> 00:00:02,000\r\nCaf\u00e9\r\n")) });
        var os = new OpenSubtitles(new HttpClient(nep), map, () => "k");
        var vtt = await os.HaalAsync("os:22");
        Assert.That(vtt, Is.EqualTo("WEBVTT\n\n1\n00:00:01.000 --> 00:00:02.000\nCaf\u00e9\n"));
        Assert.That(nep.Bodies[0], Is.EqualTo("""{"file_id":22,"sub_format":"srt"}"""));
        await os.HaalAsync("os:22");
        Assert.That(nep.Vragen, Has.Count.EqualTo(2), "tweede keer uit de cache");
        Assert.That(await os.HaalAsync("../../etc"), Is.Null);
        Assert.That(await os.HaalAsync("os:-1"), Is.Null);
    }

    [Test]
    public void Ophalen_GeenHttpsLink_WordtGeweigerd()
    {
        var os = new OpenSubtitles(new HttpClient(new Nep(_ => Json("""{"link":"http://dl.example/x.srt"}"""))), map, () => "k");
        Assert.ThrowsAsync<BronFout>(() => os.HaalAsync("os:5"));
    }
}

public class OndertitelKeuzeTests
{
    private sealed class Vast(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") });
    }

    [Test]
    public async Task Volgorde_Hash_DanRelease_DanNietSdh_DanDownloads_ForcedWeg()
    {
        const string json = """
            {"data":[
              {"attributes":{"language":"nl","release":"Film.2020.720p.WEB-ANDERS","download_count":5000,"files":[{"file_id":1}]}},
              {"attributes":{"language":"nl","release":"Film.2020.1080p.BluRay.x264-GROEP","download_count":10,"hearing_impaired":true,"files":[{"file_id":2}]}},
              {"attributes":{"language":"nl","release":"Film.2020.1080p.BluRay.x264-GROEP","download_count":3,"files":[{"file_id":3}]}},
              {"attributes":{"language":"nl","release":"iets anders","download_count":1,"moviehash_match":true,"files":[{"file_id":4}]}},
              {"attributes":{"language":"nl","release":"Film.2020.1080p.BluRay.x264-GROEP","download_count":99999,"foreign_parts_only":true,"files":[{"file_id":5}]}}
            ]}
            """;
        var map = Directory.CreateTempSubdirectory("keuze").FullName;
        try
        {
            var os = new OpenSubtitles(new HttpClient(new Vast(json)), map, () => "k");
            var lijst = await os.ZoekAsync(new Zoekvraag("Film", 2020, Release: "Film.2020.1080p.BluRay.x264-GROEP", MovieHash: "0123456789abcdef"), ["nl"]);
            Assert.That(lijst.Select(g => g.Id), Is.EqualTo(new[] { "os:4", "os:3", "os:2", "os:1" }));
        }
        finally { Directory.Delete(map, true); }
    }

    [TestCase("Film.2020.1080p.BluRay.x264-GROEP", "Film.2020.1080p.BluRay.x264-GROEP", 11)]
    [TestCase("Film 2020 GROEP", "Film.2020.1080p.BluRay.x264-GROEP", 8)]
    [TestCase("Film.2020", null, 0)]
    public void ReleaseScore_WoordenPlusGroep(string ondertitel, string? release, int verwacht) =>
        Assert.That(ReleaseScore.Van(ondertitel, release), Is.EqualTo(verwacht));
}
