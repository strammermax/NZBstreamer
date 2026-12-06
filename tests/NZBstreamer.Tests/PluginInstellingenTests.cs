using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Plugins;

namespace NZBstreamer.Tests;

public class PluginInstellingenTests
{
    private string data = "";
    [SetUp] public void Maak() => data = Directory.CreateTempSubdirectory("plugin-inst").FullName;
    [TearDown] public void Ruim() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(data, true); } catch (IOException) { } }

    private const string Manifest = """
        { "id": "ondertitels", "naam": "Ondertitels", "versie": "1.0.0", "programma": "ondertitels",
          "instellingen": [
            { "sleutel": "taal", "soort": "keuze", "label": "Taal", "standaard": "nl", "keuzes": ["nl", "en"] },
            { "sleutel": "max", "soort": "getal", "label": "Max", "standaard": 3, "min": 1, "max": 10 },
            { "sleutel": "aan", "soort": "aan", "label": "Aan", "standaard": true },
            { "sleutel": "naam", "soort": "tekst", "label": "Naam" },
            { "sleutel": "apiSleutel", "soort": "geheim", "label": "API-sleutel" } ] }
        """;

    private PluginManifest Lees()
    {
        var dir = Path.Combine(data, "plugins", "ondertitels");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), Manifest);
        var (p, f) = PluginCatalogus.Lees(Path.Combine(data, "plugins"));
        Assert.That(f, Is.Empty);
        return p.Single();
    }

    private static Dictionary<string, JsonElement> J(string json) => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;

    [Test]
    public void Standaard_Bewaren_Geheimen()
    {
        var m = Lees();
        var opslag = new PluginInstellingen(data);
        var c = opslag.VoorClient(m);
        Assert.Multiple(() =>
        {
            Assert.That(c.Waarden["taal"].GetString(), Is.EqualTo("nl"));
            Assert.That(c.Waarden.ContainsKey("naam"), Is.False);
            Assert.That(c.Geheimen["apiSleutel"], Is.False);
        });

        Assert.That(opslag.Bewaar(m, J("""{ "taal": "en", "max": 5, "apiSleutel": "geheim123" }""")), Is.Empty);
        c = new PluginInstellingen(data).VoorClient(m);
        Assert.Multiple(() =>
        {
            Assert.That(c.Waarden["taal"].GetString(), Is.EqualTo("en"));
            Assert.That(c.Waarden["max"].GetInt32(), Is.EqualTo(5));
            Assert.That(c.Geheimen["apiSleutel"], Is.True);
            Assert.That(JsonSerializer.Serialize(c), Does.Not.Contain("geheim123"));
            Assert.That(opslag.VoorPlugin(m)["apiSleutel"].GetString(), Is.EqualTo("geheim123"));
        });

        // Weglaten = houden; "" wist het geheim; null zet terug op standaard.
        opslag.Bewaar(m, J("""{ "aan": false }"""));
        Assert.That(opslag.VoorPlugin(m)["apiSleutel"].GetString(), Is.EqualTo("geheim123"));
        opslag.Bewaar(m, J("""{ "apiSleutel": "", "taal": null }"""));
        c = opslag.VoorClient(m);
        Assert.Multiple(() =>
        {
            Assert.That(c.Geheimen["apiSleutel"], Is.False);
            Assert.That(c.Waarden["taal"].GetString(), Is.EqualTo("nl"));
            Assert.That(c.Waarden["aan"].GetBoolean(), Is.False);
        });
    }

    [TestCase("""{ "taal": "de" }""", "taal")]
    [TestCase("""{ "max": 11 }""", "max")]
    [TestCase("""{ "max": "5" }""", "max")]
    [TestCase("""{ "aan": "ja" }""", "aan")]
    [TestCase("""{ "onbekend": 1 }""", "onbekend")]
    public void OngeldigeWaarde_GeeftFoutEnBewaartNiets(string json, string sleutel)
    {
        var m = Lees();
        var opslag = new PluginInstellingen(data);
        var fouten = opslag.Bewaar(m, J(json));
        Assert.That(fouten.Keys, Is.EqualTo(new[] { sleutel }));
        Assert.That(Directory.Exists(Path.Combine(data, "plugin-instellingen")), Is.False);
    }

    [TestCase("""{ "sleutel": "x", "soort": "kleur", "label": "X" }""")]
    [TestCase("""{ "sleutel": "x", "soort": "keuze", "label": "X" }""")]
    [TestCase("""{ "sleutel": "x", "soort": "geheim", "label": "X", "standaard": "a" }""")]
    public void OngeldigSchema_PluginOvergeslagen(string instelling)
    {
        var dir = Path.Combine(data, "plugins", "p");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "plugin.json"), $$"""{ "id": "p", "naam": "P", "versie": "1", "programma": "p", "instellingen": [ {{instelling}} ] }""");
        var (p, f) = PluginCatalogus.Lees(Path.Combine(data, "plugins"));
        Assert.That(p, Is.Empty);
        Assert.That(f, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Api_LezenBewarenFouten()
    {
        Lees();
        await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", data); b.UseSetting("SpotSyncMinuten", "0"); });
        using var client = fabriek.CreateClient();
        Assert.That((await client.PutAsJsonAsync("/api/plugins/ondertitels/instellingen", new { apiSleutel = "s3cr3t", max = 4 })).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var tekst = await client.GetStringAsync("/api/plugins/ondertitels/instellingen");
        Assert.That(tekst, Does.Contain("\"apiSleutel\":true").And.Contain("\"max\":4").And.Not.Contain("s3cr3t"));
        var fout = await client.PutAsJsonAsync("/api/plugins/ondertitels/instellingen", new { max = 99 });
        Assert.That(fout.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await fout.Content.ReadAsStringAsync(), Does.Contain("max"));
        Assert.That((await client.GetAsync("/api/plugins/bestaatniet/instellingen")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(await client.GetStringAsync("/api/plugins"), Does.Contain("\"instellingen\""));
    }
}
