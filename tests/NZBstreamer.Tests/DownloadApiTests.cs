using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Downloaden;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Tests;

/// <summary>PvA 1.12: eerst downloaden, dan afspelen. Uitpakken gebeurt met 7-Zip; zonder 7-Zip worden die tests overgeslagen.</summary>
public class DownloadApiTests
{
    private string map = "";
    private NepNewsserver server = null!;
    private WebApplicationFactory<Program> fabriek = null!;
    private HttpClient client = null!;

    [SetUp]
    public void Begin()
    {
        map = Path.Combine(Path.GetTempPath(), "nzbs-dl-" + Guid.NewGuid().ToString("N"));
        server = new NepNewsserver();
        new InstellingenOpslag(map).Bewaar(new Instellingen(new VerbindingInstellingen("127.0.0.1", server.Poort, Ssl: false, MaxVerbindingen: 4, SyncVerbindingen: 1)), new Geheimen());
        fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", map));
        client = fabriek.CreateClient();
    }

    [TearDown]
    public async Task Einde()
    {
        client.Dispose();
        await fabriek.DisposeAsync();
        await server.DisposeAsync();
        if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
    }

    private static void Vereist7Zip()
    {
        if (ZevenZip.Zoek() is null) Assert.Ignore("7-Zip is niet geïnstalleerd.");
    }

    private async Task<string> UploadAsync(IEnumerable<(string Naam, byte[] Data)> bestanden, string? wachtwoord = null, int deel = 7_000)
    {
        var sb = new StringBuilder("""<?xml version="1.0"?><nzb xmlns="http://www.newzbin.com/DTD/2003/nzb">""");
        if (wachtwoord is not null) sb.Append($"""<head><meta type="password">{wachtwoord}</meta></head>""");
        foreach (var (naam, data) in bestanden)
        {
            sb.Append($"""<file poster="p" date="1700000000" subject="&quot;{naam}&quot; yEnc"><groups><group>a.b.test</group></groups><segments>""");
            for (int nr = 1, begin = 0; begin < data.Length; nr++, begin += deel)
            {
                var stuk = data.AsSpan(begin, Math.Min(deel, data.Length - begin)).ToArray();
                server.Artikelen[$"{naam}.{nr}@t"] = YencDecoderTests.Encodeer(stuk, naam, nr, begin + 1, data.Length);
                sb.Append($"""<segment bytes="{stuk.Length}" number="{nr}">{naam}.{nr}@t</segment>""");
            }
            sb.Append("</segments></file>");
        }
        using var r = await client.PostAsync("/api/nzb", new StringContent(sb.Append("</nzb>").ToString()));
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK), await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }

    private async Task<JsonElement> DownloadAsync(string id, string vraag = "")
    {
        using (var start = await client.PostAsync($"/api/download/{id}{vraag}", null))
            Assert.That(start.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), await start.Content.ReadAsStringAsync());
        for (var i = 0; i < 300; i++)
        {
            var s = await client.GetFromJsonAsync<JsonElement>($"/api/download/{id}");
            if (s.GetProperty("fase").GetString() is "klaar" or "fout") return s;
            await Task.Delay(50);
        }
        Assert.Fail("Download werd niet klaar.");
        return default;
    }

    private static byte[] Testdata(string naam) => File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "testdata", "rar", naam));
    private static byte[] RarFilm(int lengte) => Enumerable.Range(0, lengte).Select(i => (byte)((i * 17 + (i >> 8)) % 251)).ToArray();

    [Test]
    public async Task Zip_WordtUitgepakt_ZonderExe_EnAfgespeeld()
    {
        Vereist7Zip();
        var film = new byte[40_000];
        new Random(3).NextBytes(film);
        using var zip = new MemoryStream();
        using (var a = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var s = a.CreateEntry("map/film.mkv").Open()) s.Write(film);
            using (var s = a.CreateEntry("setup.exe").Open()) s.Write("MZ"u8);
        }
        var id = await UploadAsync([("release.zip", zip.ToArray())]);

        var status = await DownloadAsync(id);
        Assert.That(status.GetProperty("fase").GetString(), Is.EqualTo("klaar"), status.ToString());
        Assert.Multiple(async () =>
        {
            Assert.That(status.GetProperty("video").GetString(), Is.EqualTo("film.mkv"));
            Assert.That(await client.GetByteArrayAsync($"/api/download/{id}/stream"), Is.EqualTo(film));
            Assert.That(Directory.GetFiles(map, "setup.exe", SearchOption.AllDirectories), Is.Empty);
        });
    }

    [Test]
    public async Task GecomprimeerdeRar_WordtUitgepakt()
    {
        Vereist7Zip();
        var id = await UploadAsync([("r5-compressed.rar", Testdata("r5-compressed.rar"))]);
        var status = await DownloadAsync(id);
        Assert.That(status.GetProperty("fase").GetString(), Is.EqualTo("klaar"), status.ToString());
        var bytes = await client.GetByteArrayAsync($"/api/download/{id}/stream");
        Assert.That(bytes, Is.EqualTo(RarFilm(bytes.Length)));
    }

    [Test]
    public async Task RarMetWachtwoord_VraagtErom_EnWerktMetWachtwoord()
    {
        Vereist7Zip();
        var id = await UploadAsync([("r5-encrypted.rar", Testdata("r5-encrypted.rar"))]);
        var zonder = await DownloadAsync(id);
        var fout = await DownloadAsync(id, "?wachtwoord=fout");
        var goed = await DownloadAsync(id, "?wachtwoord=test");
        Assert.Multiple(() =>
        {
            Assert.That(zonder.GetProperty("fase").GetString(), Is.EqualTo("fout"));
            Assert.That(zonder.GetProperty("wachtwoordNodig").GetBoolean(), Is.True);
            Assert.That(fout.GetProperty("melding").GetString(), Does.Contain("klopt niet"));
            Assert.That(goed.GetProperty("fase").GetString(), Is.EqualTo("klaar"), goed.ToString());
        });
    }

    [Test]
    public async Task OntbrekendStuk_ZonderPar2_GeeftFout()
    {
        var film = new byte[30_000];
        var id = await UploadAsync([("film.mkv", film)]);
        server.Artikelen.TryRemove("film.mkv.2@t", out _);
        var status = await DownloadAsync(id);
        Assert.Multiple(() =>
        {
            Assert.That(status.GetProperty("fase").GetString(), Is.EqualTo("fout"));
            Assert.That(status.GetProperty("melding").GetString(), Does.Contain("PAR2"));
        });
    }

    [Test]
    public async Task LosseVideo_Downloaden_EnVerwijderen()
    {
        var film = new byte[30_000];
        new Random(9).NextBytes(film);
        var id = await UploadAsync([("film.mkv", film)]);
        Assert.That((await DownloadAsync(id)).GetProperty("fase").GetString(), Is.EqualTo("klaar"));
        Assert.That(await client.GetByteArrayAsync($"/api/download/{id}/stream"), Is.EqualTo(film));

        using var weg = await client.DeleteAsync($"/api/download/{id}");
        using var daarna = await client.GetAsync($"/api/download/{id}");
        Assert.Multiple(() =>
        {
            Assert.That(weg.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(daarna.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(Directory.Exists(Path.Combine(map, "download", id)), Is.False);
        });
    }

    [TestCase("../../etc/passwd", "passwd")]
    [TestCase(@"..\..\boot.ini", "boot.ini")]
    [TestCase("..", "_")]
    public void Veilig_HoudtBestandsnaamBinnenDeMap(string naam, string verwacht)
        => Assert.That(DownloadBeheer.Veilig(naam), Is.EqualTo(verwacht));
}
