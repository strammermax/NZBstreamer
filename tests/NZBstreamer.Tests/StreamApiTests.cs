using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Tests;

public class StreamApiTests
{
    private string map = "";
    private NepNewsserver server = null!;
    private WebApplicationFactory<Program> fabriek = null!;
    private HttpClient client = null!;
    private byte[] film = [];

    [SetUp]
    public void Begin()
    {
        map = Path.Combine(Path.GetTempPath(), "nzbs-stream-" + Guid.NewGuid().ToString("N"));
        server = new NepNewsserver();
        new InstellingenOpslag(map).Bewaar(new Instellingen(new VerbindingInstellingen("127.0.0.1", server.Poort, Ssl: false, MaxVerbindingen: 4, SyncVerbindingen: 1)), new Geheimen());
        fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", map));
        client = fabriek.CreateClient();
        film = new byte[300_000];
        new Random(5).NextBytes(film);
    }

    [TearDown]
    public async Task Einde()
    {
        client.Dispose();
        await fabriek.DisposeAsync();
        await server.DisposeAsync();
        if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
    }

    /// <summary>Zet de film als yEnc-delen op de nepserver en geeft een bijpassende NZB.</summary>
    private string Nzb(string naam = "film.mkv", int deel = 50_000)
    {
        var sb = new StringBuilder("""<?xml version="1.0"?><nzb xmlns="http://www.newzbin.com/DTD/2003/nzb">""");
        sb.Append($"""<file poster="p" date="1700000000" subject="&quot;{naam}&quot; yEnc"><groups><group>a.b.test</group></groups><segments>""");
        for (int nr = 1, begin = 0; begin < film.Length; nr++, begin += deel)
        {
            var stuk = film.AsSpan(begin, Math.Min(deel, film.Length - begin)).ToArray();
            server.Artikelen[$"{naam}.{nr}@t"] = YencDecoderTests.Encodeer(stuk, naam, nr, begin + 1, film.Length);
            sb.Append($"""<segment bytes="{stuk.Length}" number="{nr}">{naam}.{nr}@t</segment>""");
        }
        return sb.Append("</segments></file></nzb>").ToString();
    }

    private async Task<string> UploadAsync(string nzb)
    {
        using var r = await client.PostAsync("/api/nzb", new StringContent(nzb, Encoding.UTF8, "application/x-nzb"));
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK), await r.Content.ReadAsStringAsync());
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("video").GetString(), Is.EqualTo("film.mkv"));
        return j.GetProperty("id").GetString()!;
    }

    [Test]
    public async Task HeleFilm_ViaStream()
    {
        var id = await UploadAsync(Nzb());
        using var r = await client.GetAsync($"/api/stream/{id}");
        Assert.Multiple(async () =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(r.Content.Headers.ContentType?.MediaType, Is.EqualTo("video/x-matroska"));
            Assert.That(r.Headers.AcceptRanges, Does.Contain("bytes"));
            Assert.That(await r.Content.ReadAsByteArrayAsync(), Is.EqualTo(film));
        });
    }

    [Test]
    public async Task Range_Geeft206MetJuisteBytes()
    {
        var id = await UploadAsync(Nzb());
        using var vraag = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/{id}");
        vraag.Headers.Range = new RangeHeaderValue(149_990, 150_009);       // over een segmentgrens heen
        using var r = await client.SendAsync(vraag);
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.Multiple(() =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent));
            Assert.That(r.Content.Headers.ContentRange?.ToString(), Is.EqualTo($"bytes 149990-150009/{film.Length}"));
            Assert.That(bytes, Is.EqualTo(film[149_990..150_010]));
        });
    }

    [Test]
    public async Task ZelfdeNzb_ZelfdeId()
    {
        var nzb = Nzb();
        var eerste = await UploadAsync(nzb);
        Assert.That(await UploadAsync(nzb), Is.EqualTo(eerste));
    }

    [Test]
    public async Task OngeldigeNzb_Geeft400()
    {
        using var r = await client.PostAsync("/api/nzb", new StringContent("<html/>"));
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("onbekend")]
    [TestCase("0123456789abcdef")]
    [TestCase("..%2F..%2Fsecrets")]
    public async Task OnbekendId_Geeft404(string id)
    {
        using var r = await client.GetAsync($"/api/stream/{id}");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task AlleenRar_Geeft409()
    {
        using var r = await client.PostAsync("/api/nzb", new StringContent(Nzb("film.part01.rar")));
        var id = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        using var s = await client.GetAsync($"/api/stream/{id}");
        Assert.That(s.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }
}
