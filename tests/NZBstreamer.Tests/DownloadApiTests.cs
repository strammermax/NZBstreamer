using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Downloaden;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Streamen;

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
    public async Task Alles_BoekZonderArchief_IsOpTeSlaan_ZonderExe()
    {
        var boek = new byte[20_000];
        new Random(5).NextBytes(boek);
        var id = await UploadAsync([("boek.pdf", boek), ("virus.exe", new byte[500])]);
        var klaar = await DownloadAsync(id, "?alles=true");
        Assert.That(klaar.GetProperty("fase").GetString(), Is.EqualTo("klaar"), klaar.ToString());
        Assert.That(klaar.GetProperty("melding").GetString(), Does.Contain("overgeslagen"));
        var lijst = await client.GetFromJsonAsync<JsonElement>($"/api/download/{id}/bestanden");
        Assert.That(lijst.EnumerateArray().Select(b => b.GetProperty("naam").GetString()), Is.EqualTo(new[] { "boek.pdf" }));
        using var r = await client.GetAsync($"/api/download/{id}/bestanden/0");
        Assert.That(r.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/octet-stream"));
        Assert.That(r.Content.Headers.ContentDisposition!.DispositionType, Is.EqualTo("attachment"));
        Assert.That(await r.Content.ReadAsByteArrayAsync(), Is.EqualTo(boek));
        using var weg = await client.GetAsync($"/api/download/{id}/bestanden/1");
        Assert.That(weg.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Alles_BiedtEpubCbzEnAudioboekAlsBestandenMetRangeAan()
    {
        var epub = "PK\u0003\u0004EPUB-test"u8.ToArray();
        var strip = "PK\u0003\u0004CBZ-test"u8.ToArray();
        var luisterboek = "M4B-audioboek-test"u8.ToArray();
        var id = await UploadAsync([("roman.epub", epub), ("strip.cbz", strip), ("luisterboek.m4b", luisterboek)]);
        var klaar = await DownloadAsync(id, "?alles=true");
        Assert.That(klaar.GetProperty("fase").GetString(), Is.EqualTo("klaar"), klaar.ToString());
        var bestanden = await client.GetFromJsonAsync<JsonElement>($"/api/download/{id}/bestanden");
        var verwacht = new Dictionary<string, byte[]> { ["roman.epub"] = epub, ["strip.cbz"] = strip, ["luisterboek.m4b"] = luisterboek };
        var lijst = bestanden.EnumerateArray().ToArray();
        Assert.That(lijst.Select(b => b.GetProperty("naam").GetString()), Is.EquivalentTo(verwacht.Keys));
        foreach (var bestand in lijst)
        {
            var nr = bestand.GetProperty("nr").GetInt32();
            var naam = bestand.GetProperty("naam").GetString()!;
            using var aanvraag = new HttpRequestMessage(HttpMethod.Get, $"/api/download/{id}/bestanden/{nr}");
            aanvraag.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(1, 3);
            using var antwoord = await client.SendAsync(aanvraag);
            Assert.That(antwoord.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent));
            Assert.That(antwoord.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/octet-stream"));
            Assert.That(antwoord.Content.Headers.ContentDisposition!.FileNameStar ?? antwoord.Content.Headers.ContentDisposition.FileName, Does.Contain(naam));
            Assert.That(await antwoord.Content.ReadAsByteArrayAsync(), Is.EqualTo(verwacht[naam][1..4]));
        }
    }

    [Test]
    public async Task OndertitelApi_BiedtUitgepakteSrtEnIngebouwdeTekstsporen()
    {
        var ffmpeg = NZBstreamer.Core.Downloaden.Programma.Zoek(["ffmpeg"], []);
        var ffprobe = IngebouwdeOndertitels.ZoekProbe();
        if (ffmpeg is null || ffprobe is null) Assert.Ignore("ffmpeg/ffprobe is niet beschikbaar.");
        var mapTest = Path.Combine(Path.GetTempPath(), "nzb-ondertitel-route-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(mapTest);
        try
        {
            var nl = Path.Combine(mapTest, "nl.srt");
            var video = Path.Combine(mapTest, "video.mkv");
            await File.WriteAllTextAsync(nl, "1\n00:00:00,000 --> 00:00:01,000\nGearchiveerd\n");
            var (code, output) = await NZBstreamer.Core.Downloaden.Programma.DraaiAsync(ffmpeg!, ["-hide_banner", "-loglevel", "error", "-y", "-f", "lavfi", "-i", "color=c=black:s=160x90:d=2", "-i", nl,
                "-map", "0:v", "-map", "1:0", "-c:v", "mpeg4", "-c:s", "srt", "-metadata:s:s:0", "language=nld", video], CancellationToken.None);
            Assert.That(code, Is.Zero, output);

            var id = await UploadAsync([("release.rar", [1, 2, 3])]);
            var downloadMap = Path.Combine(map, "download", id, "uitgepakt");
            Directory.CreateDirectory(Path.Combine(downloadMap, "Subs"));
            File.Copy(video, Path.Combine(downloadMap, "Film.mkv"));
            File.Copy(nl, Path.Combine(downloadMap, "Subs", "Film.nl.srt"));
            await File.WriteAllTextAsync(Path.Combine(map, "download", id, "bestanden.txt"), "uitgepakt/Film.mkv\nuitgepakt/Subs/Film.nl.srt\n");
            await File.WriteAllTextAsync(Path.Combine(map, "download", id, "video.txt"), "uitgepakt/Film.mkv");

            using var response = await client.GetAsync($"/api/stream/{id}/ondertitels");
            var tracks = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), tracks.ToString());
            Assert.That(tracks.EnumerateArray().Any(t => t.GetProperty("bron").GetString() == "archief" && t.GetProperty("bestand").GetString() == "Film.nl.srt"), Is.True);
            var embedded = tracks.EnumerateArray().Single(t => t.GetProperty("bron").GetString() == "ingebouwd");
            using var vtt = await client.GetAsync(embedded.GetProperty("url").GetString());
            Assert.That(vtt.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await vtt.Content.ReadAsStringAsync(), Does.Contain("Gearchiveerd"));
            var archive = tracks.EnumerateArray().Single(t => t.GetProperty("bron").GetString() == "archief");
            using var archiveVtt = await client.GetAsync(archive.GetProperty("url").GetString());
            Assert.That(archiveVtt.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await archiveVtt.Content.ReadAsStringAsync(), Does.Contain("WEBVTT"));
        }
        finally { Directory.Delete(mapTest, recursive: true); }
    }

    [Test]
    public async Task Alles_OnderwerpZonderAanhalingstekens_DubbeleNamenBotsenNiet()
    {
        var sb = new StringBuilder("""<?xml version="1.0"?><nzb xmlns="http://www.newzbin.com/DTD/2003/nzb">""");
        var nummer = 0;
        foreach (var echt in new[] { "Een (Radio Mix).mp3", "Twee (Club Mix).mp3" })
        {
            var data = new byte[1_000 + ++nummer];
            server.Artikelen[$"m{nummer}@t"] = YencDecoderTests.Encodeer(data, echt, 1, 1, data.Length);
            sb.Append($"""<file poster="p" date="1700000000" subject="Post - {echt} (1/1)"><groups><group>a.b.test</group></groups><segments><segment bytes="{data.Length}" number="1">m{nummer}@t</segment></segments></file>""");
        }
        using var r = await client.PostAsync("/api/nzb", new StringContent(sb.Append("</nzb>").ToString()));
        var id = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        var klaar = await DownloadAsync(id, "?alles=true");

        Assert.That(klaar.GetProperty("fase").GetString(), Is.EqualTo("klaar"), klaar.ToString());
        var lijst = await client.GetFromJsonAsync<JsonElement>($"/api/download/{id}/bestanden");
        Assert.That(lijst.EnumerateArray().Select(b => b.GetProperty("naam").GetString()), Is.EquivalentTo(new[] { "Een (Radio Mix).mp3", "Twee (Club Mix).mp3" }));
    }

    [Test]
    public async Task Zip_AllesOfSelectie()
    {
        var id = await UploadAsync([("a.mp3", new byte[1_000]), ("b.mp3", new byte[2_000]), ("c.mp3", new byte[3_000])]);
        await DownloadAsync(id, "?alles=true");
        async Task<string[]> Namen(string vraag)
        {
            using var r = await client.GetAsync($"/api/download/{id}/zip{vraag}");
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(r.Content.Headers.ContentDisposition!.DispositionType, Is.EqualTo("attachment"));
            using var zip = new ZipArchive(new MemoryStream(await r.Content.ReadAsByteArrayAsync()));
            return zip.Entries.Select(e => e.Name).ToArray();
        }
        Assert.That(await Namen(""), Is.EqualTo(new[] { "a.mp3", "b.mp3", "c.mp3" }));
        Assert.That(await Namen("?nr=2&nr=0&nr=99&naam=..%2F..%2Fx"), Is.EqualTo(new[] { "c.mp3", "a.mp3" }));
        using var niets = await client.GetAsync($"/api/download/{id}/zip?nr=99");
        Assert.That(niets.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task ZonderAlles_BoekGeeftNogSteedsFout()
    {
        var id = await UploadAsync([("boek.pdf", new byte[2_000])]);
        var s = await DownloadAsync(id);
        Assert.That(s.GetProperty("fase").GetString(), Is.EqualTo("fout"));
    }

    [Test]
    public async Task Alles_ArchiefZonderVideo_GeeftDeInhoud()
    {
        Vereist7Zip();
        using var zip = new MemoryStream();
        using (var a = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var s = a.CreateEntry("album/een.mp3").Open()) s.Write(new byte[3_000]);
            using (var s = a.CreateEntry("album/setup.exe").Open()) s.Write(new byte[100]);
        }
        var id = await UploadAsync([("album.zip", zip.ToArray())]);
        var klaar = await DownloadAsync(id, "?alles=true");
        Assert.That(klaar.GetProperty("fase").GetString(), Is.EqualTo("klaar"), klaar.ToString());
        var lijst = await client.GetFromJsonAsync<JsonElement>($"/api/download/{id}/bestanden");
        Assert.That(lijst.EnumerateArray().Select(b => b.GetProperty("naam").GetString()), Is.EqualTo(new[] { "een.mp3" }));
    }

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

    [Test]
    public async Task Overzicht_ToontDownload_EnVerwijdertEenBestand()
    {
        var id = await UploadAsync([("film.mkv", new byte[30_000])]);
        Assert.That((await DownloadAsync(id)).GetProperty("fase").GetString(), Is.EqualTo("klaar"));

        using var overzicht = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync("/api/download"));
        var item = overzicht.RootElement.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetString() == id);
        using var onbekend = await client.DeleteAsync($"/api/download/{id}/bestanden/0?naam=anders.mkv");
        Assert.Multiple(() =>
        {
            Assert.That(overzicht.RootElement.GetProperty("vrij").GetInt64(), Is.GreaterThan(0));
            Assert.That(item.GetProperty("bytes").GetInt64(), Is.GreaterThanOrEqualTo(30_000));
            Assert.That(item.GetProperty("status").GetProperty("fase").GetString(), Is.EqualTo("klaar"));
            Assert.That(onbekend.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [TestCase("../../etc/passwd", "passwd")]
    [TestCase(@"..\..\boot.ini", "boot.ini")]
    [TestCase("..", "_")]
    public void Veilig_HoudtBestandsnaamBinnenDeMap(string naam, string verwacht)
        => Assert.That(DownloadBeheer.Veilig(naam), Is.EqualTo(verwacht));
}
