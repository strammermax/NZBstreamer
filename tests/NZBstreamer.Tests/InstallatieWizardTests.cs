using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public class InstallatieWizardTests
{
    [Test]
    public async Task BrowserImportTestJson_ToontVeiligePreviewEnSlaatComputergebondenPluginpadenOver()
    {
        var data = Directory.CreateTempSubdirectory("wizard-browser-import-").FullName;
        try
        {
            var json = Encoding.UTF8.GetBytes("""{"gebruikersmodus":"een","nieuwsserver":{"host":"news.example","gebruiker":"reader","wachtwoord":"niet-tonen"},"metadata":{"tmdbSleutel":"ook-niet-tonen"},"downloadMap":null,"plugins":[{"zip":"niet-beschikbaar-op-server.zip","instellingen":{"naam":"waarde"}}]}""");
            byte[] pluginZip;
            using (var buffer = new MemoryStream())
            {
                using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
                {
                    using (var writer = new StreamWriter(zip.CreateEntry("plugin.json").Open(), Encoding.UTF8)) writer.Write("""{"id":"demo","naam":"Demo","versie":"1","programma":"demo.exe","instellingen":[{"sleutel":"naam","soort":"tekst","label":"Naam"}]}""");
                    using var executable = zip.CreateEntry("demo.exe").Open(); executable.WriteByte(1);
                }
                pluginZip = buffer.ToArray();
            }
            var (voorbeeld, fout) = InrichtingTestBestand.VoorbeeldJson(json);
            Assert.That(fout, Is.Null);
            Assert.Multiple(() =>
            {
                Assert.That(voorbeeld!.Nieuwsserver, Is.True);
                Assert.That(voorbeeld.Metadata, Is.True);
                Assert.That(voorbeeld.PluginZipAantal, Is.EqualTo(1));
            });
            var (gelukt, importFout) = await InrichtingTestBestand.ImporteerJsonAsync(data, json, new Dictionary<string, byte[]> { ["niet-beschikbaar-op-server.zip"] = pluginZip });
            Assert.That(gelukt, Is.True, importFout);
            var instellingen = new InstellingenOpslag(data);
            Assert.That(instellingen.LeesInstellingen().Verbindingen.Host, Is.EqualTo("news.example"));
            Assert.That(instellingen.LeesGeheimen().NewsWachtwoord, Is.EqualTo("niet-tonen"));
            Assert.That(instellingen.LeesGeheimen().TmdbSleutel, Is.EqualTo("ook-niet-tonen"));
            Assert.That(Directory.Exists(Path.Combine(data, "plugins", "demo")), Is.True);
            var pluginWaarden = new PluginInstellingen(data).VoorPlugin(new PluginManifest("demo", "Demo", "1", "demo.exe", Instellingen: [new("naam", "tekst", "Naam")]));
            Assert.That(pluginWaarden["naam"].GetString(), Is.EqualTo("waarde"));
        }
        finally { Directory.Delete(data, true); }
    }

    [Test]
    public async Task BrowserImportTestJsonPreviewEnMultipartImport_HersteltOokPluginZip()
    {
        var data = Directory.CreateTempSubdirectory("wizard-http-import-").FullName;
        try
        {
            var json = Encoding.UTF8.GetBytes("""{"gebruikersmodus":"een","nieuwsserver":{"host":"news.example","gebruiker":"reader","wachtwoord":"safe-secret"},"plugins":[{"zip":"C:\\oude-pc\\demo.zip"}]}""");
            byte[] pluginZip;
            using (var buffer = new MemoryStream())
            {
                using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
                {
                    using (var writer = new StreamWriter(zip.CreateEntry("plugin.json").Open(), Encoding.UTF8)) writer.Write("""{"id":"demo","naam":"Demo","versie":"1","programma":"demo.exe"}""");
                    using var executable = zip.CreateEntry("demo.exe").Open(); executable.WriteByte(1);
                }
                pluginZip = buffer.ToArray();
            }
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(w => w.UseSetting("Data", data));
            using var client = factory.CreateClient();
            var preview = await client.PostAsJsonAsync("/api/instellen/test-json/voorbeeld", new { bestand = Convert.ToBase64String(json) });
            Assert.That(preview.StatusCode, Is.EqualTo(HttpStatusCode.OK), await preview.Content.ReadAsStringAsync());
            var previewJson = await preview.Content.ReadAsStringAsync();
            Assert.That(previewJson, Does.Contain("demo.zip").And.Not.Contain("safe-secret"));
            using var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(json), "bestand", "test.json");
            form.Add(new ByteArrayContent(pluginZip), "plugins", "demo.zip");
            var imported = await client.PostAsync("/api/instellen/test-json", form);
            Assert.That(imported.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), await imported.Content.ReadAsStringAsync());
            Assert.That(new InstellingenOpslag(data).LeesGeheimen().NewsWachtwoord, Is.EqualTo("safe-secret"));
            Assert.That(Directory.Exists(Path.Combine(data, "plugins", "demo")), Is.True);
        }
        finally { Directory.Delete(data, true); }
    }

    [Test]
    public async Task TestJson_ConfigureertNieuweInstallatieZonderGeheimenTeTonenEnOverschrijftNiet()
    {
        var root = Directory.CreateTempSubdirectory("wizard-test-json-").FullName;
        try
        {
            var data = Path.Combine(root, "data");
            var json = Path.Combine(root, "test.json");
            var zipPath = Path.Combine(root, "demo.zip");
            using (var zip = new ZipArchive(File.Create(zipPath), ZipArchiveMode.Create))
            {
                using (var writer = new StreamWriter(zip.CreateEntry("plugin.json").Open(), Encoding.UTF8)) writer.Write("""{"id":"demo","naam":"Demo","versie":"1","programma":"demo.exe","instellingen":[{"sleutel":"naam","soort":"tekst","label":"Naam"},{"sleutel":"token","soort":"geheim","label":"Token"}]}""");
                using var executable = zip.CreateEntry("demo.exe").Open(); executable.WriteByte(1);
            }
            await File.WriteAllTextAsync(json, """{"gebruikersmodus":"meerdere","beheerder":{"naam":"beheer","wachtwoord":"wachtwoord-lang-genoeg"},"nieuwsserver":{"host":"news.example","poort":563,"tls":true,"gebruiker":"reader","wachtwoord":"news-secret","maxVerbindingen":6},"metadata":{"tmdbSleutel":"tmdb-secret","mdbListSleutel":"mdb-secret"},"downloadMap":"downloads","sabnzbd":{"url":"http://sab.local","apiSleutel":"sab-secret"},"dagenSpots":45,"plugins":[{"zip":"demo.zip","instellingen":{"naam":"Jan","token":"plugin-secret"}}]}""");
            var output = new StringWriter();
            var wizard = new InstallatieWizard(new StringReader(""), output);

            Assert.That(await wizard.ProbeerInrichtingBestandAsync(data, json), Is.True);
            var settings = new InstellingenOpslag(data);
            Assert.Multiple(() =>
            {
                Assert.That(settings.LeesInstellingen().Verbindingen.Host, Is.EqualTo("news.example"));
                Assert.That(settings.LeesInstellingen().AchtergrondOfStandaard.PeriodeDagen, Is.EqualTo(45));
                Assert.That(settings.LeesInstellingen().SabnzbdOfStandaard.Url, Is.EqualTo("http://sab.local"));
                Assert.That(settings.LeesGeheimen().NewsWachtwoord, Is.EqualTo("news-secret"));
                Assert.That(settings.LeesGeheimen().TmdbSleutel, Is.EqualTo("tmdb-secret"));
                Assert.That(settings.LeesGeheimen().CijferSleutel, Is.EqualTo("mdb-secret"));
                Assert.That(settings.LeesGeheimen().SabnzbdApiSleutel, Is.EqualTo("sab-secret"));
                Assert.That(new GebruikersOpslag(data).LijstGebruikers().Single().Naam, Is.EqualTo("beheer"));
                var manifest = NZBstreamer.Core.Plugins.PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins.Single();
                var pluginWaarden = new NZBstreamer.Core.Plugins.PluginInstellingen(data).VoorPlugin(manifest);
                Assert.That(pluginWaarden["naam"].GetString(), Is.EqualTo("Jan"));
                Assert.That(pluginWaarden["token"].GetString(), Is.EqualTo("plugin-secret"));
                Assert.That(output.ToString(), Does.Not.Contain("secret"));
            });
            await File.WriteAllTextAsync(json, "{}");
            Assert.That(await wizard.ProbeerInrichtingBestandAsync(data, json), Is.False);
            Assert.That(settings.LeesInstellingen().Verbindingen.Host, Is.EqualTo("news.example"));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(root, true); }
    }

    [Test]
    public async Task TestJson_OngeldigeInvoerLaatWizardBeschikbaarEnSlaatNietsOp()
    {
        var root = Directory.CreateTempSubdirectory("wizard-test-json-invalid-").FullName;
        try
        {
            var json = Path.Combine(root, "test.json");
            await File.WriteAllTextAsync(json, """{"gebruikersmodus":"hacker","nieuwsserver":{"wachtwoord":"nooit-loggen"}}""");
            var output = new StringWriter();
            var wizard = new InstallatieWizard(new StringReader(""), output);
            Assert.That(await wizard.ProbeerInrichtingBestandAsync(Path.Combine(root, "data"), json), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "data", "settings.json")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "data", "secrets.json")), Is.False);
            Assert.That(output.ToString(), Does.Contain("gebruikersmodus").And.Not.Contain("nooit-loggen"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Test]
    public async Task ConsoleWizard_MaaktAdminEnBewaartOptioneleSleutelZonderGeheimTeTonen()
    {
        var data = Directory.CreateTempSubdirectory("wizard-console-").FullName;
        try
        {
            var geheimen = new Queue<string>(["beheer-wachtwoord-lang", "tmdb-geheim", ""]);
            var zipPad = Path.Combine(data, "demo.zip");
            using (var zip = new ZipArchive(File.Create(zipPad), ZipArchiveMode.Create))
            {
                var manifest = zip.CreateEntry("plugin.json");
                using (var writer = new StreamWriter(manifest.Open(), Encoding.UTF8))
                    writer.Write("""{"id":"demo","naam":"Demo","versie":"1","programma":"demo","instellingen":[{"sleutel":"naam","soort":"tekst","label":"Naam"},{"sleutel":"token","soort":"geheim","label":"Token"}]}""");
                zip.CreateEntry("demo");
                zip.CreateEntry("demo.exe");
            }
            geheimen.Enqueue("plugin-geheim");
            var uitvoer = new StringWriter();
            var invoer = string.Join(Environment.NewLine, "2", "beheer", "", "", "", "", "", "30", "", "", zipPad, "Jan", "") + Environment.NewLine;
            var wizard = new InstallatieWizard(new StringReader(invoer), uitvoer,
                () => geheimen.Dequeue(), (_, _) => throw new AssertionException("Lege nieuwsserver mag geen verbindingstest doen."),
                (_, _) => Task.FromResult(true), (_, _) => Task.FromResult(true));

            Assert.That(await wizard.UitvoerenAsync(data), Is.Zero);
            Assert.Multiple(() =>
            {
                Assert.That(new GebruikersOpslag(data).LijstGebruikers().Single().Rol, Is.EqualTo("beheerder"));
                Assert.That(new InstellingenOpslag(data).LeesGeheimen().TmdbSleutel, Is.EqualTo("tmdb-geheim"));
                var plugin = NZBstreamer.Core.Plugins.PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins.Single();
                var pluginWaarden = new NZBstreamer.Core.Plugins.PluginInstellingen(data).VoorPlugin(plugin);
                Assert.That(pluginWaarden["naam"].GetString(), Is.EqualTo("Jan"));
                Assert.That(pluginWaarden["token"].GetString(), Is.EqualTo("plugin-geheim"));
                Assert.That(uitvoer.ToString(), Does.Not.Contain("beheer-wachtwoord-lang"));
                Assert.That(uitvoer.ToString(), Does.Not.Contain("tmdb-geheim"));
                Assert.That(uitvoer.ToString(), Does.Not.Contain("plugin-geheim"));
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }

    [Test]
    public async Task ConsoleWizard_TestEnBewaartOptioneleSabnzbdSleutelAlsGeheim()
    {
        var data = Directory.CreateTempSubdirectory("wizard-sab-").FullName;
        try
        {
            var geheimen = new Queue<string>(["", "", "sab-geheim"]);
            var uitvoer = new StringWriter();
            var wizard = new InstallatieWizard(new StringReader(string.Join(Environment.NewLine, "1", "", "", "", "", "", "30", "", "http://sab.local", "") + Environment.NewLine), uitvoer,
                () => geheimen.Dequeue(), (_, _) => throw new AssertionException("Lege nieuwsserver mag geen verbindingstest doen."),
                (_, _) => Task.FromResult(true), (_, _) => Task.FromResult(true),
                (url, sleutel) => Task.FromResult(url == "http://sab.local" && sleutel == "sab-geheim"));

            Assert.That(await wizard.UitvoerenAsync(data), Is.Zero);
            var opslag = new InstellingenOpslag(data);
            Assert.Multiple(() =>
            {
                Assert.That(opslag.LeesInstellingen().SabnzbdOfStandaard.Url, Is.EqualTo("http://sab.local"));
                Assert.That(opslag.LeesGeheimen().SabnzbdApiSleutel, Is.EqualTo("sab-geheim"));
                Assert.That(uitvoer.ToString(), Does.Not.Contain("sab-geheim"));
            });
        }
        finally { Directory.Delete(data, true); }
    }

    [Test]
    public async Task ConsoleWizard_SlaatBestaandeInstallatieOverZonderInvoerTeLezen()
    {
        var data = Directory.CreateTempSubdirectory("wizard-existing-").FullName;
        try
        {
            var opslag = new InstellingenOpslag(data);
            opslag.Bewaar(Instellingen.Standaard with { Bijnaam = "bestaand" }, new Geheimen(NewsWachtwoord: "bewaard"));
            var wizard = new InstallatieWizard(new StringReader(""), new StringWriter());

            Assert.That(await wizard.UitvoerenAsync(data), Is.EqualTo(1));
            Assert.That(opslag.LeesInstellingen().Bijnaam, Is.EqualTo("bestaand"));
            Assert.That(opslag.LeesGeheimen().NewsWachtwoord, Is.EqualTo("bewaard"));
        }
        finally { Directory.Delete(data, true); }
    }

    [Test]
    public async Task ConsoleWizard_SlaatGeenOngeldigeMetadatasleutelOp()
    {
        var data = Directory.CreateTempSubdirectory("wizard-invalid-key-").FullName;
        try
        {
            var uitvoer = new StringWriter();
            var wizard = new InstallatieWizard(new StringReader("1\n\n\n\n\n\n\n"), uitvoer,
                () => "geheim-test", (_, _) => throw new AssertionException("Lege nieuwsserver mag geen verbindingstest doen."),
                (_, _) => Task.FromResult(false));

            Assert.That(await wizard.UitvoerenAsync(data), Is.EqualTo(3));
            Assert.Multiple(() =>
            {
                Assert.That(File.Exists(Path.Combine(data, "settings.json")), Is.False);
                Assert.That(uitvoer.ToString(), Does.Not.Contain("geheim-test"));
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }
}
