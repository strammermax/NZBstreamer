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
            var uitvoer = new StringWriter();
            var wizard = new InstallatieWizard(new StringReader("2\nbeheer\n\n\n\n\n\n\n"), uitvoer,
                () => geheimen.Dequeue(), (_, _) => throw new AssertionException("Lege nieuwsserver mag geen verbindingstest doen."),
                (_, _) => Task.FromResult(true), (_, _) => Task.FromResult(true));

            Assert.That(await wizard.UitvoerenAsync(data), Is.Zero);
            Assert.Multiple(() =>
            {
                Assert.That(new GebruikersOpslag(data).LijstGebruikers().Single().Rol, Is.EqualTo("beheerder"));
                Assert.That(new InstellingenOpslag(data).LeesGeheimen().TmdbSleutel, Is.EqualTo("tmdb-geheim"));
                Assert.That(uitvoer.ToString(), Does.Not.Contain("beheer-wachtwoord-lang"));
                Assert.That(uitvoer.ToString(), Does.Not.Contain("tmdb-geheim"));
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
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
