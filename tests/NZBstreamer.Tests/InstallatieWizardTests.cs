using System.IO.Compression;
using System.Text;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public class InstallatieWizardTests
{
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
