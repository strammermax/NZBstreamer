using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class ReleaseNaamTests
{
    [TestCase("Spider-Man.No.Way.Home.2021.2160p.WEB-DL.x265", "Spider-Man No Way Home", 2021, "2160p", "WEB-DL", "H.265", "spider man no way home|2021")]
    [TestCase("Spider-Man No Way Home (2021) 1080p BluRay x264 NL subs", "Spider-Man No Way Home", 2021, "1080p", "BluRay", "H.264", "spider man no way home|2021")]
    [TestCase("1917 2019 1080p BluRay", "1917", 2019, "1080p", "BluRay", null, "1917|2019")]
    [TestCase("Blade Runner 2049 2017 4K HDR", "Blade Runner 2049", 2017, "2160p", null, null, "blade runner 2049|2017")]
    [TestCase("Amélie 2001 720p", "Amélie", 2001, "720p", null, null, "amelie|2001")]
    [TestCase("Fast & Furious 2009 1080p", "Fast & Furious", 2009, "1080p", null, null, "fast and furious|2009")]
    [TestCase("Een film zonder kenmerken", "Een film zonder kenmerken", null, null, null, null, "een film zonder kenmerken")]
    public void Film(string naam, string titel, int? jaar, string? res, string? bron, string? codec, string sleutel)
    {
        var r = ReleaseNaam.Lees(naam);
        Assert.Multiple(() =>
        {
            Assert.That(r.Titel, Is.EqualTo(titel));
            Assert.That(r.Jaar, Is.EqualTo(jaar));
            Assert.That(r.Resolutie, Is.EqualTo(res));
            Assert.That(r.Bron, Is.EqualTo(bron));
            Assert.That(r.Codec, Is.EqualTo(codec));
            Assert.That(r.Sleutel, Is.EqualTo(sleutel));
            Assert.That(r.IsSerie, Is.False);
        });
    }

    [TestCase("Top.Gear.S01E02.720p.HDTV", "Top Gear", 1, 2, "top gear|s01e02")]
    [TestCase("The Office US S05E14 1080p WEB", "The Office US", 5, 14, "the office us|s05e14")]
    [TestCase("Doctor Who 2005 S03 Complete", "Doctor Who", 3, null, "doctor who|s03")]
    [TestCase("Friends 3x07 NL", "Friends", 3, 7, "friends|s03e07")]
    [TestCase("De Mol - Seizoen 2 NL", "De Mol", 2, null, "de mol|s02")]
    [TestCase("Dark Season 3 Episode 4 1080p", "Dark", 3, 4, "dark|s03e04")]
    [TestCase("Flikken Maastricht Seizoen 12 Afl 5", "Flikken Maastricht", 12, 5, "flikken maastricht|s12e05")]
    public void Serie(string naam, string titel, int seizoen, int? aflevering, string sleutel)
    {
        var r = ReleaseNaam.Lees(naam);
        Assert.Multiple(() =>
        {
            Assert.That(r.Titel, Is.EqualTo(titel));
            Assert.That(r.Seizoen, Is.EqualTo(seizoen));
            Assert.That(r.Aflevering, Is.EqualTo(aflevering));
            Assert.That(r.Sleutel, Is.EqualTo(sleutel));
        });
    }
}

public class GroeperenTests
{
    private string map = "";

    [SetUp] public void Begin() => map = Path.Combine(Path.GetTempPath(), "nzbs-groep-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void Einde()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
    }

    private static SpotKop Kop(string id, string titel, int dagen, int cat = 0) =>
        new(id, titel, "", "p", cat, ["a9"], 1000, DateTimeOffset.UtcNow.AddDays(-dagen), 7, true, "S");

    [Test]
    public async Task Gegroepeerd_EenRijPerFilmMetAantalVersies()
    {
        using var index = new SpotIndex(map);
        await index.BewaarAsync("free.pt", 10, [
            Kop("1@s", "Dune 2021 1080p BluRay", 3),
            Kop("2@s", "Dune.2021.2160p.WEB-DL", 1),
            Kop("3@s", "Dune 1984 720p", 2),
            Kop("4@s", "Album 2021", 0, cat: 1),
            Kop("5@s", "Album 2021", 0, cat: 1),
        ], []);

        var g = index.Zoek(new SpotZoekVraag(Gegroepeerd: true));
        Assert.Multiple(() =>
        {
            Assert.That(g.Totaal, Is.EqualTo(3), "zelfde muziekalbum wordt over spots gegroepeerd");
            Assert.That(g.Spots.Single(s => s.MessageId == "2@s").Versies, Is.EqualTo(2), "nieuwste versie staat voor de groep");
            Assert.That(g.Spots.Single(s => s.Groep == "muziek|album 2021").Versies, Is.EqualTo(2), "albums worden samengevoegd");
            Assert.That(g.Spots.Any(s => s.MessageId == "1@s"), Is.False);
            Assert.That(index.Zoek(new SpotZoekVraag()).Totaal, Is.EqualTo(5), "zonder groeperen alles");
            Assert.That(index.Zoek(new SpotZoekVraag(Groep: "dune|2021")).Spots.Select(s => s.MessageId), Is.EqualTo(new[] { "2@s", "1@s" }));
        });
    }

    [Test]
    public async Task OudeDatabase_KrijgtGroepBijOpenen()
    {
        using (var index = new SpotIndex(map))
            await index.BewaarAsync("free.pt", 10, [Kop("1@s", "Dune 2021 1080p", 1)], []);
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(map, "spots.db")};Pooling=false"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "UPDATE spots SET groep = NULL";
            cmd.ExecuteNonQuery();
        }
        using var opnieuw = new SpotIndex(map);
        Assert.That(opnieuw.Zoek(new SpotZoekVraag()).Spots[0].Groep, Is.EqualTo("dune|2021"));
    }
}
