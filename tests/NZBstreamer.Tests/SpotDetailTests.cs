using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotDetailTests
{
    private const string Xml = """<Spotnet><Posting><Key>7</Key><Created>1700000000</Created><Poster>Spotter</Poster><Tag>tag1</Tag><Title>Film &amp; Zo (2024)</Title><Description>Regel 1[br]Regel 2 & meer</Description><Image Width='350' Height='263'><Segment>img1@spot.net</Segment></Image><Size>734003200</Size><Category>01<Sub>01a09</Sub><Sub>01b04</Sub><Sub>01z00</Sub></Category><NZB><Segment>nzb1@spot.net</Segment><Segment>nzb2@spot.net</Segment></NZB></Posting></Spotnet>""";

    private static List<string> Kop(RSA rsa, string messageId, string xml = Xml)
    {
        static string B(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace("/", "-s").Replace("+", "-p");
        var p = rsa.ExportParameters(false);
        var sig = rsa.SignData(Encoding.Latin1.GetBytes($"<{messageId}>"), HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
        var kop = new List<string> { "From: Spotter <x@y>", "Date: Tue, 14 Nov 2023 22:13:20 +0000" };
        for (var i = 0; i < xml.Length; i += 900) kop.Add("X-XML: " + xml.Substring(i, Math.Min(900, xml.Length - i)));
        kop.Add($"X-User-Key: <RSAKeyValue><Modulus>{Convert.ToBase64String(p.Modulus!)}</Modulus><Exponent>{Convert.ToBase64String(p.Exponent!)}</Exponent></RSAKeyValue>");
        kop.Add("X-User-Signature: " + B(sig));
        return kop;
    }

    [Test]
    public void Lees_VolledigeSpot()
    {
        using var rsa = RSA.Create(768);
        var s = SpotDetail.Lees("abc@spot.net", Kop(rsa, "abc@spot.net"));
        Assert.That(s, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(s!.Geverifieerd, Is.True);
            Assert.That(s.SpotterId, Is.EqualTo(SpotFormaat.SpotterId(rsa.ExportParameters(false).Modulus!)));
            Assert.That(s.Titel, Is.EqualTo("Film & Zo (2024)"));
            Assert.That(s.Beschrijving, Is.EqualTo("Regel 1\nRegel 2 & meer"), "kale & wordt hersteld (CDATA)");
            Assert.That(s.Categorie, Is.Zero);
            Assert.That(s.SubCats, Is.EqualTo(new[] { "a9", "b4", "z0" }));
            Assert.That(s.Grootte, Is.EqualTo(734003200));
            Assert.That(s.Nzb, Is.EqualTo(new[] { "nzb1@spot.net", "nzb2@spot.net" }));
            Assert.That(s.Afbeelding, Is.EqualTo(new[] { "img1@spot.net" }));
            Assert.That((s.AfbeeldingBreedte, s.AfbeeldingHoogte), Is.EqualTo((350, 263)));
            Assert.That(s.Datum.ToUnixTimeSeconds(), Is.EqualTo(1700000000));
        });
    }

    [Test]
    public void Lees_AndereMessageId_NietGeverifieerd()
    {
        using var rsa = RSA.Create(768);
        Assert.That(SpotDetail.Lees("ander@spot.net", Kop(rsa, "abc@spot.net"))?.Geverifieerd, Is.False);
    }

    [Test]
    public void Lees_ZonderXml_OfTeGroot_GeeftNull()
    {
        using var rsa = RSA.Create(768);
        Assert.Multiple(() =>
        {
            Assert.That(SpotDetail.Lees("a@b", ["From: x <y@z>"]), Is.Null);
            Assert.That(SpotDetail.Lees("a@b", Kop(rsa, "a@b", "<Spotnet>" + new string('x', SpotDetail.MaxXml) + "</Spotnet>")), Is.Null);
        });
    }

    [Test]
    public void ParseXml_DtdWordtGeweigerd()
        => Assert.That(SpotDetail.ParseXml("""<!DOCTYPE x [<!ENTITY a "aaaa">]><Spotnet>&a;</Spotnet>"""), Is.Null);

    /// <summary>Codeert zoals een Spotnet-client: = \0 \r \n vervangen, dan in regels geknipt.</summary>
    private static byte[] AlsArtikel(byte[] data)
    {
        var uit = new List<byte>();
        foreach (var b in data)
        {
            switch (b)
            {
                case (byte)'=': uit.AddRange("=D"u8.ToArray()); break;
                case (byte)'\n': uit.AddRange("=C"u8.ToArray()); break;
                case (byte)'\r': uit.AddRange("=B"u8.ToArray()); break;
                case 0: uit.AddRange("=A"u8.ToArray()); break;
                default: uit.Add(b); break;
            }
        }
        var regels = new List<byte>();
        for (var i = 0; i < uit.Count; i += 900)
        {
            regels.AddRange(uit.Skip(i).Take(900));
            regels.AddRange("\r\n"u8.ToArray());
        }
        return regels.ToArray();
    }

    [Test]
    public async Task LeesBinair_NzbUitTweeArtikelen()
    {
        var nzb = Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?>\n<nzb>\r\n" + string.Concat(Enumerable.Range(0, 300).Select(i => $"<file subject=\"x={i}\"/>\n")) + "</nzb>");
        using var z = new MemoryStream();
        using (var d = new DeflateStream(z, CompressionLevel.Optimal, leaveOpen: true)) d.Write(nzb);
        var gecodeerd = AlsArtikel(z.ToArray());
        await using var server = new NepNewsserver();
        var helft = gecodeerd.Length / 2 / 902 * 902;          // op een regelgrens knippen
        server.Artikelen["nzb1@spot.net"] = gecodeerd[..helft];
        server.Artikelen["nzb2@spot.net"] = gecodeerd[helft..];
        await using var pool = new NntpPool(new NntpInstellingen("127.0.0.1", server.Poort, false, null, null, 1));
        Assert.That(await SpotDetail.LeesBinairAsync(pool, ["nzb1@spot.net", "nzb2@spot.net"], gecomprimeerd: true), Is.EqualTo(nzb));
    }

    [Test]
    public void Ontsnap_Bytes()
        => Assert.That(SpotDetail.Ontsnap("a=Ab=Bc=Cd=De=X"u8), Is.EqualTo(new byte[] { (byte)'a', 0, (byte)'b', (byte)'\r', (byte)'c', (byte)'\n', (byte)'d', (byte)'=', (byte)'e', (byte)'=', (byte)'X' }));
}

public class RuweNfoTests
{
    [Test]
    public async Task NfoWordtAlsPlatteTekstOpgehaaldBegrensdEnGecachet()
    {
        const string id = "ruwe-nfo@spot.net";
        var map = Directory.CreateTempSubdirectory("ruwe-nfo-").FullName;
        await using var server = new NepNewsserver();
        server.Koppen[id] = ["Subject: Spotnet bericht", "X-XML: <Spotnet><Posting/></Spotnet>"];
        server.Artikelen[id] = Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><Inhoud>Regel één</Inhoud>\r\n");
        server.Koppen["ongeldige-utf8@spot.net"] = ["Subject: ongeldige byte"];
        server.Artikelen["ongeldige-utf8@spot.net"] = [(byte)'x', 0xFF, (byte)'y'];
        server.Koppen["te-groot@spot.net"] = ["Subject: groot"];
        server.Artikelen["te-groot@spot.net"] = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat(new string('x', 8190) + "\r\n", 65)));
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
            using var client = factory.CreateClient();
            Assert.That((await client.GetAsync("/api/spots/ruwe-nfo%40spot.net/nfo")).StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            new InstellingenOpslag(map).Bewaar(new Instellingen(new VerbindingInstellingen("127.0.0.1", server.Poort, Ssl: false, MaxVerbindingen: 2, SyncVerbindingen: 1)), new Geheimen());

            var antwoord = await client.GetAsync("/api/spots/ruwe-nfo%40spot.net/nfo");
            Assert.That(antwoord.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(antwoord.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/plain"));
            Assert.That(antwoord.Content.Headers.ContentType?.CharSet, Is.EqualTo("utf-8"));
            var tekst = await antwoord.Content.ReadAsStringAsync();
            Assert.That(tekst, Does.Contain("Subject: Spotnet bericht\r\nX-XML: <Spotnet><Posting/></Spotnet>\r\n\r\n<?xml"));
            Assert.That(tekst, Does.Contain("Regel één"));
            Assert.That((await client.GetAsync("/api/spots/ruwe-nfo%40spot.net/nfo")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(server.Heads, Is.EqualTo(1), "tweede aanvraag komt uit de artikelcache");
            var ongeldigeUtf8 = await client.GetStringAsync("/api/spots/ongeldige-utf8%40spot.net/nfo");
            Assert.That(ongeldigeUtf8, Does.Contain("xÿy"), "ongeldige UTF-8 wordt verliesloos als Latin-1 getoond");
            Assert.That((await client.GetAsync("/api/spots/ontbreekt%40spot.net/nfo")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That((await client.GetAsync("/api/spots/te-groot%40spot.net/nfo")).StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(); var geslotenPoort = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
            new InstellingenOpslag(map).Bewaar(new Instellingen(new VerbindingInstellingen("127.0.0.1", geslotenPoort, Ssl: false, MaxVerbindingen: 2, SyncVerbindingen: 1)), new Geheimen());
            await factory.Services.GetRequiredService<NZBstreamer.Core.Nntp.Verbindingen>().VernieuwAsync();
            Assert.That((await client.GetAsync("/api/spots/faalt%40spot.net/nfo")).StatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(map, recursive: true); } catch (IOException) { }
        }
    }
}

public class AfbeeldingCacheTests
{
    [Test]
    public async Task HaaltEenKeer_EnVerkleint()
    {
        var ffmpeg = NZBstreamer.Core.Downloaden.Programma.Zoek(["ffmpeg"], []);
        if (ffmpeg is null) Assert.Ignore("ffmpeg is niet beschikbaar.");
        var map = Path.Combine(Path.GetTempPath(), "nzbs-img-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(map);
        try
        {
            var bron = Path.Combine(map, "bron.jpg");
            var (code, uit) = await NZBstreamer.Core.Downloaden.Programma.DraaiAsync(ffmpeg!, ["-hide_banner", "-loglevel", "error", "-y",
                "-f", "lavfi", "-i", "testsrc=size=800x600", "-frames:v", "1", bron], CancellationToken.None);
            Assert.That(code, Is.Zero, uit);
            var jpg = await File.ReadAllBytesAsync(bron);

            await using var server = new NepNewsserver();
            using var rsa = RSA.Create(768);
            var xml = "<Spotnet><Posting><Key>7</Key><Title>T</Title><Image Width='800' Height='600'><Segment>img@spot.net</Segment></Image><Category>01</Category></Posting></Spotnet>";
            server.Koppen["s@spot.net"] = [.. xml.Chunk(900).Select(c => "X-XML: " + new string(c))];
            var gecodeerd = new List<byte>();
            foreach (var b in jpg) gecodeerd.AddRange(b switch { (byte)'=' => "=D"u8.ToArray(), (byte)'\n' => "=C"u8.ToArray(), (byte)'\r' => "=B"u8.ToArray(), 0 => "=A"u8.ToArray(), _ => [b] });
            server.Artikelen["img@spot.net"] = [.. gecodeerd.Chunk(900).SelectMany(r => r.Concat("\r\n"u8.ToArray()))];
            await using var pool = new NntpPool(new NntpInstellingen("127.0.0.1", server.Poort, false, null, null, 2));
            var cache = new AfbeeldingCache(Path.Combine(map, "cache"), () => pool, () => pool, () => ffmpeg);

            var a = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => cache.HaalAsync("s@spot.net", null)));
            var klein = await cache.HaalAsync("s@spot.net", 200);
            var geen = await cache.HaalAsync("onbekend@spot.net", null);
            Assert.Multiple(async () =>
            {
                Assert.That(server.Heads, Is.EqualTo(2), "één keer voor de spot (5 tegelijk), één keer voor de onbekende");
                Assert.That(await File.ReadAllBytesAsync(a[0]!.Pad), Is.EqualTo(jpg));
                Assert.That(a[0]!.Type, Is.EqualTo("image/jpeg"));
                Assert.That(klein!.Pad, Does.EndWith("-200.jpg"));
                Assert.That(new FileInfo(klein.Pad).Length, Is.LessThan(jpg.Length));
                Assert.That(geen, Is.Null);
                Assert.That(await cache.HaalAsync("onbekend@spot.net", null), Is.Null);
                Assert.That(server.Heads, Is.EqualTo(2), "'geen afbeelding' wordt onthouden");
            });
        }
        finally { Directory.Delete(map, recursive: true); }
    }
}

public class SpotReactiesTests
{
    [TestCase("<abc.7.x.y@spot.net>", "abc@spot.net", 7)]
    [TestCase("<abc.0.x.y.z@spot.net>", "abc@spot.net", 0)]
    [TestCase("<abc.x.y@spot.net>", "abc@spot.net", 0)]
    [TestCase("<abc.11.x.y@spot.net>", "abc@spot.net", 0)]
    public void UitOverzicht_SpotEnWaardering(string id, string spot, int waardering)
    {
        var r = SpotReacties.UitOverzicht(new OverzichtRegel(1, "Re: x", "Henk <a@b>", "Tue, 14 Nov 2023 22:13:20 +0000", id));
        Assert.Multiple(() =>
        {
            Assert.That(r?.Spot, Is.EqualTo(spot));
            Assert.That(r?.Reactie.Waardering, Is.EqualTo(waardering));
            Assert.That(r?.Reactie.Poster, Is.EqualTo("Henk"));
        });
    }

    [TestCase("<geenpunt@spot.net>")]
    [TestCase("<zonderat>")]
    public void UitOverzicht_GeenReactie(string id)
        => Assert.That(SpotReacties.UitOverzicht(new OverzichtRegel(1, "", "x <y@z>", "", id)), Is.Null);

    [Test]
    public async Task VulAan_TekstEnHandtekening()
    {
        static string B(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace("/", "-s").Replace("+", "-p");
        using var rsa = RSA.Create(768);
        var p = rsa.ExportParameters(false);
        const string id = "abc.0.x.y@spot.net";
        await using var server = new NepNewsserver();
        server.Koppen[id] = ["From: Henk <a@b>",
            $"X-User-Key: <RSAKeyValue><Modulus>{Convert.ToBase64String(p.Modulus!)}</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>",
            "X-User-Signature: " + B(rsa.SignData(Encoding.Latin1.GetBytes($"<{id}>"), HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1))];
        server.Artikelen[id] = Encoding.UTF8.GetBytes("Password: geheim[br]bedankt!\r\n");
        await using var pool = new NntpPool(new NntpInstellingen("127.0.0.1", server.Poort, false, null, null, 1));
        var leeg = new Reactie(id, "Henk", DateTimeOffset.UnixEpoch, 0, null, false, null);

        var r = await SpotReacties.VulAanAsync(pool, pool, leeg);
        var weg = await SpotReacties.VulAanAsync(pool, pool, leeg with { MessageId = "weg.0.x.y@spot.net" });
        Assert.Multiple(() =>
        {
            Assert.That(r.Tekst, Is.EqualTo("Password: geheim\nbedankt!"));
            Assert.That(r.Geverifieerd, Is.True);
            Assert.That(r.SpotterId, Is.EqualTo(SpotFormaat.SpotterId(p.Modulus!)));
            Assert.That(weg.Tekst, Is.EqualTo(""));
        });
    }
}
