using System.IO.Compression;
using System.Text;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public class InstallatieWizardTests
{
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
