using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Tests;

public class InstellingenTests
{
    private string map = "";
    private WebApplicationFactory<Program> fabriek = null!;
    private HttpClient client = null!;

    [SetUp]
    public void Begin()
    {
        map = Path.Combine(Path.GetTempPath(), "nzbs-test-" + Guid.NewGuid().ToString("N"));
        fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", map));
        client = fabriek.CreateClient();
    }

    [TearDown]
    public async Task Einde()
    {
        client.Dispose();
        await fabriek.DisposeAsync();
        if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
    }

    private static object Wijziging(string host = "news.example.org", int poort = 563, bool ssl = true, string? ww = null, int max = 10, int sync = 2)
        => new { host, poort, ssl, gebruiker = "jan", wachtwoord = ww, maxVerbindingen = max, syncVerbindingen = sync, retentieJaren = (int?)null };

    [Test]
    public async Task Leeg_GeeftStandaardwaarden()
    {
        var j = await client.GetFromJsonAsync<JsonElement>("/api/instellingen/verbindingen");
        Assert.Multiple(() =>
        {
            Assert.That(j.GetProperty("poort").GetInt32(), Is.EqualTo(563));
            Assert.That(j.GetProperty("wachtwoordIngesteld").GetBoolean(), Is.False);
        });
    }

    [Test]
    public async Task CentraleBlacklist_HeeftStandaardadres()
    {
        using var antwoord = await client.GetAsync("/api/instellingen/blacklist");
        var json = await antwoord.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(json.GetProperty("url").GetString(), Is.EqualTo("https://spotlist.store/spotnet/blacklist.xml"));
    }

    [Test]
    public async Task ServerMappen_BiedtStartmappenZonderBestandenAan()
    {
        using var antwoord = await client.GetAsync("/api/instellingen/mappen");
        Assert.That(antwoord.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await antwoord.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(json.GetProperty("mappen").GetArrayLength(), Is.GreaterThan(0));
        Assert.That(json.GetProperty("huidig").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Opslaan_WachtwoordKomtNooitTerug_EnStaatApart()
    {
        using var put = await client.PutAsJsonAsync("/api/instellingen/verbindingen", Wijziging(ww: "geheim123"));
        Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var tekst = await client.GetStringAsync("/api/instellingen/verbindingen");
        var j = JsonDocument.Parse(tekst).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(tekst, Does.Not.Contain("geheim123"));
            Assert.That(j.GetProperty("wachtwoordIngesteld").GetBoolean(), Is.True);
            Assert.That(j.GetProperty("streamVerbindingen").GetInt32(), Is.EqualTo(8));
            Assert.That(File.ReadAllText(Path.Combine(map, "settings.json")), Does.Not.Contain("geheim123"));
            Assert.That(File.ReadAllText(Path.Combine(map, "secrets.json")), Does.Contain("geheim123"));
        });
        if (!OperatingSystem.IsWindows())
            Assert.That(File.GetUnixFileMode(Path.Combine(map, "secrets.json")), Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite));
    }

    [Test]
    public async Task WachtwoordNull_BlijftStaan_LegeTekstWist()
    {
        (await client.PutAsJsonAsync("/api/instellingen/verbindingen", Wijziging(ww: "geheim"))).Dispose();
        (await client.PutAsJsonAsync("/api/instellingen/verbindingen", Wijziging(ww: null))).Dispose();
        var j = await client.GetFromJsonAsync<JsonElement>("/api/instellingen/verbindingen");
        Assert.That(j.GetProperty("wachtwoordIngesteld").GetBoolean(), Is.True);
        (await client.PutAsJsonAsync("/api/instellingen/verbindingen", Wijziging(ww: ""))).Dispose();
        j = await client.GetFromJsonAsync<JsonElement>("/api/instellingen/verbindingen");
        Assert.That(j.GetProperty("wachtwoordIngesteld").GetBoolean(), Is.False);
    }

    [TestCase("", 563, true, 10, 2, "host")]
    [TestCase("news.example.org", 0, true, 10, 2, "poort")]
    [TestCase("news.example.org", 119, false, 10, 2, "ssl")]
    [TestCase("news.example.org", 563, true, 4, 4, "syncVerbindingen")]
    [TestCase("news.example.org", 563, true, 1, 1, "maxVerbindingen")]
    public async Task OngeldigeInvoer_Geeft400MetVeld(string host, int poort, bool ssl, int max, int sync, string veld)
    {
        using var put = await client.PutAsJsonAsync("/api/instellingen/verbindingen", Wijziging(host, poort, ssl, max: max, sync: sync));
        var j = await put.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Multiple(() =>
        {
            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(j.GetProperty("fouten").TryGetProperty(veld, out _), Is.True, j.ToString());
        });
    }

    [Test]
    public async Task Test_GoedEnFoutWachtwoord()
    {
        await using var server = new NepNewsserver { Gebruiker = "jan", Wachtwoord = "geheim" };
        using var goed = await client.PostAsJsonAsync("/api/instellingen/verbindingen/test", Wijziging("127.0.0.1", server.Poort, ssl: false, ww: "geheim"));
        using var fout = await client.PostAsJsonAsync("/api/instellingen/verbindingen/test", Wijziging("127.0.0.1", server.Poort, ssl: false, ww: "fout"));
        var g = await goed.Content.ReadFromJsonAsync<JsonElement>();
        var f = await fout.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Multiple(() =>
        {
            Assert.That(g.GetProperty("ok").GetBoolean(), Is.True, g.ToString());
            Assert.That(f.GetProperty("ok").GetBoolean(), Is.False);
            Assert.That(f.GetProperty("code").GetInt32(), Is.EqualTo(481));
        });
    }

    [Test]
    public async Task Test_ZonderWachtwoord_GebruiktOpgeslagenWachtwoord()
    {
        await using var server = new NepNewsserver { Gebruiker = "jan", Wachtwoord = "geheim" };
        (await client.PutAsJsonAsync("/api/instellingen/verbindingen", Wijziging("127.0.0.1", server.Poort, ssl: false, ww: "geheim"))).Dispose();
        using var r = await client.PostAsJsonAsync("/api/instellingen/verbindingen/test", Wijziging("127.0.0.1", server.Poort, ssl: false, ww: null));
        Assert.That((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ok").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Test_OnbereikbareServer_GeeftNetteMelding()
    {
        using var r = await client.PostAsJsonAsync("/api/instellingen/verbindingen/test", Wijziging("127.0.0.1", 1, ssl: false));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Multiple(() =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(j.GetProperty("ok").GetBoolean(), Is.False);
            Assert.That(j.GetProperty("melding").GetString(), Does.StartWith("Verbinden mislukt"));
        });
    }

    [Test]
    public async Task Pools_SyncEnStream_SamenBinnenMaximum()
    {
        await using var server = new NepNewsserver();
        for (var i = 0; i < 30; i++) server.Artikelen[$"{i}@t"] = "x\r\n"u8.ToArray();
        var opslag = new InstellingenOpslag(map);
        opslag.Bewaar(new Instellingen(new VerbindingInstellingen("127.0.0.1", server.Poort, Ssl: false, MaxVerbindingen: 4, SyncVerbindingen: 1)), new Geheimen());
        await using var v = new Verbindingen(opslag);
        await Task.WhenAll(Enumerable.Range(0, 30).Select(i => (i % 2 == 0 ? v.Sync : v.Stream).HaalBodyAsync($"{i}@t")));
        Assert.That(server.MaxTegelijk, Is.LessThanOrEqualTo(4));
    }
}
