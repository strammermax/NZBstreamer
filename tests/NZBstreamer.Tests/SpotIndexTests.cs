using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotIndexTests
{
    private string map = "";

    [SetUp] public void Begin() => map = Path.Combine(Path.GetTempPath(), "nzbs-spots-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void Einde()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
    }

    private static SpotKop Kop(string id, string titel, int cat = 0, string[]? subs = null, string poster = "Spotter", int dagen = 0, string? spotter = "S1")
        => new(id, titel, "", poster, cat, subs ?? ["a9"], 1000, DateTimeOffset.UtcNow.AddDays(-dagen), 7, true, spotter);

    [Test]
    public async Task Bewaar_EnZoeken()
    {
        using var index = new SpotIndex(map);
        var nieuw = await index.BewaarAsync("free.pt", 100, [
            Kop("1@s", "Spider-Man No Way Home 2021 2160p", subs: ["a9", "b4", "d15"], dagen: 3),
            Kop("2@s", "Spider-Man Homecoming 1080p", dagen: 1),
            Kop("3@s", "Top Gear S01E01", cat: 0, subs: ["a1", "z1"]),
            Kop("4@s", "Muziekalbum", cat: 1, poster: "Ander"),
            Kop("1@s", "dubbel wordt genegeerd"),
        ], []);
        Assert.Multiple(() =>
        {
            Assert.That(nieuw, Is.EqualTo(4));
            Assert.That(index.Laatste("free.pt"), Is.EqualTo(100));
            Assert.That(index.Zoek(new SpotZoekVraag("spider man")).Spots.Select(s => s.MessageId), Is.EqualTo(new[] { "2@s", "1@s" }), "nieuwste eerst");
            Assert.That(index.Zoek(new SpotZoekVraag("spid")).Totaal, Is.EqualTo(2), "prefix");
            Assert.That(index.Zoek(new SpotZoekVraag("2160p")).Spots.Single().MessageId, Is.EqualTo("1@s"));
            Assert.That(index.Zoek(new SpotZoekVraag(Categorie: 1)).Spots.Single().Titel, Is.EqualTo("Muziekalbum"));
            Assert.That(index.Zoek(new SpotZoekVraag(SubCats: ["z1"])).Spots.Single().MessageId, Is.EqualTo("3@s"));
            Assert.That(index.Zoek(new SpotZoekVraag(SubCats: ["a9", "d15"])).Spots.Single().MessageId, Is.EqualTo("1@s"));
            Assert.That(index.Zoek(new SpotZoekVraag(Poster: "Ander")).Totaal, Is.EqualTo(1));
            Assert.That(index.Zoek(new SpotZoekVraag(PerPagina: 2, Pagina: 2)).Spots, Has.Count.EqualTo(2));
            Assert.That(index.Zoek(new SpotZoekVraag("\" OR 1=1 --")).Totaal, Is.Zero, "geen FTS-injectie");
        });
    }

    [Test]
    public async Task Dispose_VerwijdertAlleenEigenSpot()
    {
        using var index = new SpotIndex(map);
        await index.BewaarAsync("g", 1, [Kop("1@s", "Een", spotter: "S1"), Kop("2@s", "Twee", spotter: "S2")], []);
        await index.BewaarAsync("g", 2, [], [("1@s", "S1"), ("2@s", "S1")]);
        Assert.That(index.Zoek(new SpotZoekVraag()).Spots.Select(s => s.MessageId), Is.EqualTo(new[] { "2@s" }));
    }

    [TestCase("Tue, 14 Nov 2023 22:13:20 +0000", 1700000000)]
    [TestCase("14 Nov 2023 22:13:20 GMT", 1700000000)]
    [TestCase("Tue, 14 Nov 2023 23:13:20 +0100 (CET)", 1700000000)]
    public void Datum_Rfc5322(string tekst, long unix)
        => Assert.That(SpotSync.Datum(tekst).ToUnixTimeSeconds(), Is.EqualTo(unix));

    /// <summary>Zelf-ondertekende spot (keyid 7): publieke sleutel in de header, hashcash op de message-id.</summary>
    internal static string[] ZelfOndertekend(RSA rsa, string titel, string poster, string datum, out string messageId)
    {
        static string B(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace("/", "-s").Replace("+", "-p");
        var i = 0;
        do messageId = $"t{i++}@spot.net";
        while (!Convert.ToHexStringLower(SHA1.HashData(Encoding.Latin1.GetBytes($"<{messageId}>"))).StartsWith("0000"));
        var kop = "17a9b4d15z0.734003200.x.1700000000.0.0";
        var h = rsa.SignData(Encoding.Latin1.GetBytes(titel + kop + poster), HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
        return [titel, $"{poster} <{B(rsa.ExportParameters(false).Modulus!)}@{kop}.{B(h)}>", datum, $"<{messageId}>"];
    }

    [Test]
    public async Task Sync_EnApi_EindTotEind()
    {
        await using var server = new NepNewsserver();
        using var rsa = RSA.Create(768);
        var spotA = ZelfOndertekend(rsa, "Een Film 2024 1080p", "Spotter", "Tue, 14 Nov 2023 22:13:20 +0000", out var idA);
        var nep = (string[])spotA.Clone();
        nep[0] = "Vervalst";
        nep[3] = "<nep@spot.net>";
        server.Groepen["free.pt"] = new SortedDictionary<long, string[]> { [5] = spotA, [6] = nep, [7] = ["geen spot", "x <y@z>", "", "<q@r>"] };
        new InstellingenOpslag(map).Bewaar(new Instellingen(new VerbindingInstellingen("127.0.0.1", server.Poort, Ssl: false, MaxVerbindingen: 2, SyncVerbindingen: 1)), new Geheimen());
        await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
        using var client = fabriek.CreateClient();

        using (var start = await client.PostAsync("/api/spots/sync", null)) Assert.That(start.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        JsonElement status = default;
        for (var i = 0; i < 100; i++)
        {
            status = await client.GetFromJsonAsync<JsonElement>("/api/spots/sync");
            if (status.GetProperty("laatste").GetInt64() == 7 && !status.GetProperty("bezig").GetBoolean()) break;
            await Task.Delay(50);
        }
        var lijst = await client.GetFromJsonAsync<JsonElement>("/api/spots?q=film");
        Assert.Multiple(() =>
        {
            Assert.That(status.GetProperty("spots").GetInt32(), Is.EqualTo(1), status.ToString());
            Assert.That(lijst.GetProperty("totaal").GetInt32(), Is.EqualTo(1));
            var s = lijst.GetProperty("spots")[0];
            Assert.That(s.GetProperty("messageId").GetString(), Is.EqualTo(idA));
            Assert.That(s.GetProperty("titel").GetString(), Is.EqualTo("Een Film 2024 1080p"));
            Assert.That(s.GetProperty("spotterId").GetString(), Is.Not.Null.And.Not.Empty);
            Assert.That(s.GetProperty("subCats").GetArrayLength(), Is.EqualTo(4));
        });
    }
}

public class SpotIndexReactiesTests
{
    [Test]
    public async Task Reacties_TellenEnWaardering()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzbs-re-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var index = new SpotIndex(map);
            await index.BewaarAsync("free.pt", 1, [new SpotKop("s@spot.net", "Film", "", "P", 0, ["a9"], 1, DateTimeOffset.UtcNow, 7, true, "X")], []);
            Reactie R(string id, int w, int dag) => new(id, "H", DateTimeOffset.FromUnixTimeSeconds(1700000000 + dag), w, null, false, null);
            await index.BewaarReactiesAsync("free.usenet", 9, [(R("s.8.a.b@spot.net", 8, 2), "s@spot.net"), (R("s.0.c.d@spot.net", 0, 1), "s@spot.net"),
                (R("s.6.e.f@spot.net", 6, 3), "s@spot.net"), (R("s.8.a.b@spot.net", 8, 2), "s@spot.net")]);
            await index.ZetReactieAsync(R("s.0.c.d@spot.net", 0, 1) with { Tekst = "hoi", Geverifieerd = true, SpotterId = "Z" });
            var rij = index.Zoek(new SpotZoekVraag()).Spots.Single();
            var lijst = index.Reacties("<s@spot.net>");
            Assert.Multiple(() =>
            {
                Assert.That(rij.Reacties, Is.EqualTo(3));
                Assert.That(rij.Waardering, Is.EqualTo(7.0), "0 telt niet mee");
                Assert.That(lijst.Select(r => r.MessageId), Is.EqualTo(new[] { "s.0.c.d@spot.net", "s.8.a.b@spot.net", "s.6.e.f@spot.net" }));
                Assert.That(lijst[0].Tekst, Is.EqualTo("hoi"));
                Assert.That(lijst[0].Geverifieerd, Is.True);
                Assert.That(lijst[1].Tekst, Is.Null);
                Assert.That(index.Laatste("free.usenet"), Is.EqualTo(9));
            });
        }
        finally { if (Directory.Exists(map)) Directory.Delete(map, recursive: true); }
    }
}
