using NZBstreamer.Core.Streamen;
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
    private string Nzb(string naam = "film.mkv", int deel = 50_000) => NzbVan([(naam, film)], deel);

    private string NzbVan(IEnumerable<(string Naam, byte[] Data)> bestanden, int deel = 50_000, string? wachtwoord = null)
    {
        var sb = new StringBuilder("""<?xml version="1.0"?><nzb xmlns="http://www.newzbin.com/DTD/2003/nzb">""");
        if (wachtwoord is not null) sb.Append($"""<head><meta type="password">{wachtwoord}</meta></head>""");
        foreach (var (naam, data) in bestanden) Bestand(sb, naam, data, deel);
        return sb.Append("</nzb>").ToString();
    }

    private void Bestand(StringBuilder sb, string naam, byte[] film, int deel)
    {
        sb.Append($"""<file poster="p" date="1700000000" subject="&quot;{naam}&quot; yEnc"><groups><group>a.b.test</group></groups><segments>""");
        for (int nr = 1, begin = 0; begin < film.Length; nr++, begin += deel)
        {
            var stuk = film.AsSpan(begin, Math.Min(deel, film.Length - begin)).ToArray();
            server.Artikelen[$"{naam}.{nr}@t"] = YencDecoderTests.Encodeer(stuk, naam, nr, begin + 1, film.Length);
            sb.Append($"""<segment bytes="{stuk.Length}" number="{nr}">{naam}.{nr}@t</segment>""");
        }
        sb.Append("</segments></file>");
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
    public async Task Ondertitels_UitDeRelease_AlsVtt()
    {
        var srt = Encoding.Latin1.GetBytes("1\r\n00:00:01,500 --> 00:00:03,000\r\nHé daar\r\n");
        var id = await UploadAsync(NzbVan([("film.mkv", film), ("Film.2020.eng.srt", "1\n00:00:01,000 --> 00:00:02,000\nHi\n"u8.ToArray()), ("Film.2020.nl.srt", srt)]));
        var lijst = await client.GetFromJsonAsync<JsonElement>($"/api/nzb/{id}/ondertitels");
        Assert.That(lijst.GetArrayLength(), Is.EqualTo(2));
        Assert.That(lijst[0].GetProperty("taal").GetString(), Is.EqualTo("nl"), "Nederlands eerst");
        using var r = await client.GetAsync($"/api/nzb/{id}/ondertitel?bestand=Film.2020.nl.srt");
        Assert.That(r.Content.Headers.ContentType!.MediaType, Is.EqualTo("text/vtt"));
        var vtt = await r.Content.ReadAsStringAsync();
        Assert.That(vtt, Does.StartWith("WEBVTT\n\n").And.Contain("00:00:01.500 --> 00:00:03.000").And.Contain("Hé daar"));
        Assert.That((await client.GetAsync($"/api/nzb/{id}/ondertitel?bestand=film.mkv")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "alleen ondertitels");
        var mh = await client.GetFromJsonAsync<JsonElement>($"/api/nzb/{id}/moviehash");
        Assert.That(mh.GetProperty("hash").GetString(), Is.EqualTo(await MovieHash.BerekenAsync(new MemoryStream(film))));
        Assert.That(mh.GetProperty("grootte").GetInt64(), Is.EqualTo(film.Length));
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
        using var opnieuw = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/{id}");
        opnieuw.Headers.Range = new RangeHeaderValue(149_990, 150_009);
        using var tweede = await client.SendAsync(opnieuw);
        _ = await tweede.Content.ReadAsByteArrayAsync();
        var verbruik = await client.GetFromJsonAsync<JsonElement>("/api/verbruik");
        Assert.That(verbruik.GetProperty("items").GetArrayLength(), Is.EqualTo(1));
        Assert.That(verbruik.GetProperty("items")[0].GetProperty("bytes").GetInt64(), Is.EqualTo(40));
    }

    [TestCase("bytes=-1000", 299_000, 299_999)]          // laatste 1000 bytes
    [TestCase("bytes=299990-", 299_990, 299_999)]         // open einde
    [TestCase("bytes=0-0", 0, 0)]                         // één byte
    [TestCase("bytes=299999-400000", 299_999, 299_999)]   // einde voorbij de film: afgekapt
    public async Task Range_Randgevallen(string range, int van, int tot)
    {
        var id = await UploadAsync(Nzb());
        using var vraag = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/{id}");
        vraag.Headers.TryAddWithoutValidation("Range", range);
        using var r = await client.SendAsync(vraag);
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.Multiple(() =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent));
            Assert.That(r.Content.Headers.ContentRange?.ToString(), Is.EqualTo($"bytes {van}-{tot}/{film.Length}"));
            Assert.That(bytes, Is.EqualTo(film[van..(tot + 1)]));
        });
    }

    [Test]
    public async Task Range_VoorbijHetEinde_Geeft416()
    {
        var id = await UploadAsync(Nzb());
        using var vraag = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/{id}");
        vraag.Headers.Range = new RangeHeaderValue(film.Length, film.Length + 10);
        using var r = await client.SendAsync(vraag);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.RequestedRangeNotSatisfiable));
        Assert.That(r.Content.Headers.ContentRange?.ToString(), Is.EqualTo($"bytes */{film.Length}"));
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

    private static byte[] Testdata(string naam) => File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "testdata", "rar", naam));

    /// <summary>Inhoud zoals testdata/rar/maak.ps1 die maakt.</summary>
    private static byte[] RarFilm(int lengte) => Enumerable.Range(0, lengte).Select(i => (byte)((i * 17 + (i >> 8)) % 251)).ToArray();

    [TestCase("r4-multi", 3)]
    [TestCase("r5-multi", 4)]
    public async Task RarMeerdelig_StreamtFilmUitArchief(string archief, int delen)
    {
        var volumes = Enumerable.Range(1, delen).Select(i => ($"{archief}.part{i}.rar", Testdata($"{archief}.part{i}.rar"))).ToList();
        using var up = await client.PostAsync("/api/nzb", new StringContent(NzbVan(volumes.AsEnumerable().Reverse(), deel: 7_000)));
        var id = (await up.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        var verwacht = RarFilm(61_000);

        using var heel = await client.GetAsync($"/api/stream/{id}");
        Assert.That(heel.StatusCode, Is.EqualTo(HttpStatusCode.OK), await heel.Content.ReadAsStringAsync());
        Assert.That(await heel.Content.ReadAsByteArrayAsync(), Is.EqualTo(verwacht));

        using var vraag = new HttpRequestMessage(HttpMethod.Get, $"/api/stream/{id}");
        vraag.Headers.Range = new RangeHeaderValue(19_000, 41_999);           // over volumegrenzen
        using var r = await client.SendAsync(vraag);
        Assert.Multiple(async () =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent));
            Assert.That(await r.Content.ReadAsByteArrayAsync(), Is.EqualTo(verwacht[19_000..42_000]));
        });
    }

    [Test]
    public async Task RarAlbum_InhoudEnStreamUitAlleDelen()
    {
        byte[] een = RarFilm(900), twee = RarFilm(1400)[300..], drie = RarFilm(800)[100..];
        var deel1 = Rar5Volume(0, true, ("album/01.mp3", een, false, false), ("album/02.mp3", twee[..500], false, true));
        var deel2 = Rar5Volume(1, false, ("album/02.mp3", twee[500..], true, false), ("album/03.mp3", drie, false, false));
        using var up = await client.PostAsync("/api/nzb", new StringContent(NzbVan([("a.part1.rar", deel1), ("a.part2.rar", deel2)])));
        var id = (await up.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();

        var inhoud = await client.GetFromJsonAsync<JsonElement>($"/api/nzb/{id}/inhoud");
        var namen = inhoud.GetProperty("bestanden").EnumerateArray().Select(b => b.GetProperty("naam").GetString());
        using var laatste = await client.GetAsync($"/api/stream/{id}?bestand={Uri.EscapeDataString("album/03.mp3")}");

        Assert.That(namen, Is.EqualTo(new[] { "album/01.mp3", "album/02.mp3", "album/03.mp3" }));
        Assert.That(await laatste.Content.ReadAsByteArrayAsync(), Is.EqualTo(drie));
    }

    /// <summary>Een klein RAR5-volume zonder compressie; per bestand het stuk dat in dit deel staat.</summary>
    private static byte[] Rar5Volume(int nummer, bool volgt, params (string Naam, byte[] Data, bool SplitVoor, bool SplitNa)[] bestanden)
    {
        static byte[] Getal(long w)
        {
            var uit = new List<byte>();
            do { uit.Add((byte)((w & 0x7f) | (w > 0x7f ? 0x80L : 0))); w >>= 7; } while (w > 0);
            return [.. uit];
        }
        static uint Crc(byte[] data)
        {
            var crc = 0xFFFFFFFFu;
            foreach (var b in data)
            {
                crc ^= b;
                for (var i = 0; i < 8; i++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return ~crc;
        }
        var uit = new MemoryStream();
        void Blok(byte[] kop, byte[]? data = null)
        {
            byte[] metLengte = [.. Getal(kop.Length), .. kop];
            uit.Write(BitConverter.GetBytes(Crc(metLengte)));
            uit.Write(metLengte);
            if (data is not null) uit.Write(data);
        }
        uit.Write([0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00]);
        Blok(nummer == 0 ? [1, 0, 1] : [1, 0, 3, .. Getal(nummer)]);
        foreach (var (naam, data, voor, na) in bestanden)
        {
            var n = System.Text.Encoding.UTF8.GetBytes(naam);
            var vlaggen = 2 | (voor ? 8 : 0) | (na ? 16 : 0);
            Blok([2, .. Getal(vlaggen), .. Getal(data.Length), 0, .. Getal(Totaal(naam, data.Length)), 0, 0, 1, .. Getal(n.Length), .. n], data);
        }
        Blok([5, 0, (byte)(volgt ? 1 : 0)]);
        return uit.ToArray();

        static long Totaal(string naam, int hier) => naam.EndsWith("02.mp3", StringComparison.Ordinal) ? 1100 : hier;
    }

    [TestCase("r5-encrypted")]        // ook headers versleuteld (-hp)
    [TestCase("r5-encrypted-data")]   // alleen data versleuteld (-p)
    public async Task RarMetWachtwoord_UitNzbOfVraag(string archief)
    {
        // Zonder wachtwoordboek (5.7): anders onthoudt de server "test" en opent hij het daarna ook bij "fout".
        using (var uit = await client.PutAsJsonAsync("/api/instellingen/wachtwoorden", new { aan = false, maxKandidaten = 10 }))
            Assert.That(uit.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var verwacht = RarFilm(1024);
        async Task<HttpResponseMessage> Stream(string? metaWachtwoord, string vraag = "")
        {
            using var up = await client.PostAsync("/api/nzb", new StringContent(NzbVan([($"{archief}.rar", Testdata($"{archief}.rar"))], wachtwoord: metaWachtwoord)));
            var id = (await up.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
            return await client.GetAsync($"/api/stream/{id}{vraag}");
        }

        using var zonder = await Stream(null);
        var melding = await zonder.Content.ReadFromJsonAsync<JsonElement>();
        using var uitNzb = await Stream("test");
        using var uitVraag = await Stream(null, "?wachtwoord=test");
        using var fout = await Stream(null, "?wachtwoord=fout");
        using var foutDanMeta = await Stream("test", "?wachtwoord=fout");   // volgende kandidaat (uit de NZB) wint
        Assert.Multiple(async () =>
        {
            Assert.That(zonder.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(melding.GetProperty("wachtwoordNodig").GetBoolean(), Is.True);
            Assert.That(await uitNzb.Content.ReadAsByteArrayAsync(), Is.EqualTo(verwacht));
            Assert.That(await uitVraag.Content.ReadAsByteArrayAsync(), Is.EqualTo(verwacht));
            Assert.That(await foutDanMeta.Content.ReadAsByteArrayAsync(), Is.EqualTo(verwacht));
            Assert.That(fout.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(await fout.Content.ReadAsStringAsync(), Does.Contain("klopt niet"));
        });
    }

    [Test]
    public async Task RarMetWachtwoord_BoekOnthoudtWerkendWachtwoord()
    {
        using (var aan = await client.PutAsJsonAsync("/api/instellingen/wachtwoorden", new { aan = true, maxKandidaten = 10 }))
            Assert.That(aan.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        async Task<HttpResponseMessage> Stream(string vraag)
        {
            using var up = await client.PostAsync("/api/nzb", new StringContent(NzbVan([("r5-encrypted.rar", Testdata("r5-encrypted.rar"))])));
            var id = (await up.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
            return await client.GetAsync($"/api/stream/{id}{vraag}");
        }
        using var eerst = await Stream("?wachtwoord=test");
        using var daarna = await Stream("");                          // zelfde archief, niets ingevuld: boek weet het
        Assert.Multiple(() =>
        {
            Assert.That(eerst.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(daarna.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task Mp4_ZetMkvMetAc3OmVoorDeBrowser()
    {
        var ffmpeg = NZBstreamer.Core.Downloaden.Programma.Zoek(["ffmpeg"], []);
        if (ffmpeg is null) Assert.Ignore("ffmpeg is niet beschikbaar.");
        var mkv = Path.Combine(map, "proef.mkv");
        Directory.CreateDirectory(map);
        var (code, uitvoer) = await NZBstreamer.Core.Downloaden.Programma.DraaiAsync(ffmpeg!, ["-hide_banner", "-loglevel", "error", "-y",
            "-f", "lavfi", "-i", "testsrc=size=160x90:rate=10:duration=2", "-f", "lavfi", "-i", "sine=duration=2",
            "-c:v", "mpeg4", "-c:a", "ac3", "-shortest", mkv], CancellationToken.None);
        Assert.That(code, Is.Zero, uitvoer);
        film = await File.ReadAllBytesAsync(mkv);

        var id = await UploadAsync(Nzb(deel: 20_000));
        using var r = await client.GetAsync($"/api/stream/{id}/mp4");
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.Multiple(() =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK), Encoding.UTF8.GetString(bytes.Take(300).ToArray()));
            Assert.That(r.Content.Headers.ContentType?.MediaType, Is.EqualTo("video/mp4"));
            Assert.That(Encoding.ASCII.GetString(bytes, 4, 4), Is.EqualTo("ftyp"));
            Assert.That(bytes, Has.Length.GreaterThan(5_000));
        });
    }

    [Test]
    public async Task Snelheidstest_MeetPerAantalVerbindingen()
    {
        var id = await UploadAsync(Nzb(deel: 10_000));
        using var r = await client.PostAsync($"/api/instellingen/verbindingen/snelheidstest/{id}?stappen=1,2", null);
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Multiple(() =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK), j.ToString());
            Assert.That(j.EnumerateArray().First().GetProperty("verbindingen").GetInt32(), Is.EqualTo(1));
            Assert.That(j.EnumerateArray().Sum(m => m.GetProperty("segmenten").GetInt32()), Is.EqualTo(30));   // NZB is op
        });
        var verbruik = await client.GetFromJsonAsync<JsonElement>("/api/verbruik/totalen?per=dag");
        Assert.That(verbruik.EnumerateArray().Sum(x => x.GetProperty("gedownload").GetInt64()), Is.GreaterThan(0));
    }

    [Test]
    public async Task RarGecomprimeerd_Geeft409MetMelding()
    {
        using var up = await client.PostAsync("/api/nzb", new StringContent(NzbVan([("r5-compressed.rar", Testdata("r5-compressed.rar"))])));
        var id = (await up.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        using var s = await client.GetAsync($"/api/stream/{id}");
        Assert.Multiple(async () =>
        {
            Assert.That(s.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(await s.Content.ReadAsStringAsync(), Does.Contain("gecomprimeerd"));
        });
    }
}
