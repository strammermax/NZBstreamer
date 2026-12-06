using NZBstreamer.Core.Bibliotheek;

namespace NZBstreamer.Tests;

public class BibliotheekTests
{
    private string data = "", map = "";
    [SetUp] public void Maak() { data = Directory.CreateTempSubdirectory("bib-data").FullName; map = Directory.CreateTempSubdirectory("bib-map").FullName; }
    [TearDown] public void Ruim() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); foreach (var d in new[] { data, map }) try { Directory.Delete(d, true); } catch (IOException) { } }

    [TestCase("Spider-Man.No.Way.Home.2021.2160p.WEB-DL.x265", null, null, "Films/Spider-Man No Way Home (2021)/Spider-Man No Way Home (2021).strm")]
    [TestCase("Spider-Man.No.Way.Home.2021.2160p", "Spider-Man: No Way Home", 2021, "Films/Spider-Man No Way Home (2021)/Spider-Man No Way Home (2021).strm")]
    [TestCase("Top.Gear.S01E02.720p", null, null, "Series/Top Gear/Season 01/Top Gear S01E02.strm")]
    [TestCase("Top Gear S03 COMPLETE", null, null, "Series/Top Gear/Season 03/Top Gear S03.strm")]
    [TestCase("Iets zonder jaar 1080p", null, null, "Films/Iets zonder jaar/Iets zonder jaar.strm")]
    public void RelatiefPad(string release, string? titel, int? jaar, string verwacht)
        => Assert.That(StrmBibliotheek.RelatiefPad(release, titel, jaar), Is.EqualTo(verwacht));

    [TestCase("a/b\\c:d*e?f\"g<h>i|j", "a b c d e f g h i j")]
    [TestCase("..", "Onbekend")]
    [TestCase("eind. . ", "eind")]
    [TestCase("", "Onbekend")]
    public void Veilig(string invoer, string verwacht) => Assert.That(StrmBibliotheek.Veilig(invoer), Is.EqualTo(verwacht));

    [Test]
    public void VoegToe_SchrijftStrmMetAdres_VerwijderRuimtOp()
    {
        var bib = new StrmBibliotheek(data);
        var item = bib.VoegToe(map, "http://server:8100/", "abcdef0123456789", "Top.Gear.S01E02.720p");
        var pad = Path.Combine(map, "Series", "Top Gear", "Season 01", "Top Gear S01E02.strm");
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(pad), Is.EqualTo("http://server:8100/api/stream/abcdef0123456789\n"));
            Assert.That(item.Titel, Is.EqualTo("Top Gear"));
            Assert.That(new StrmBibliotheek(data).Lijst(), Has.Count.EqualTo(1));
        });
        Assert.That(bib.Verwijder(map, "abcdef0123456789"), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(pad), Is.False);
            Assert.That(Directory.Exists(Path.Combine(map, "Series")), Is.False, "lege mappen weg");
            Assert.That(Directory.Exists(map), Is.True, "de bibliotheekmap zelf blijft");
            Assert.That(bib.Verwijder(map, "abcdef0123456789"), Is.False);
        });
    }

    [Test]
    public void VoegToe_AndereNaam_VerplaatstOudBestand()
    {
        var bib = new StrmBibliotheek(data);
        bib.VoegToe(map, "http://s", "abcdef0123456789", "Film 2020 1080p");
        bib.VoegToe(map, "http://s", "abcdef0123456789", "Film 2020 1080p", "Echte Titel", 2020);
        Assert.That(Directory.GetFiles(map, "*.strm", SearchOption.AllDirectories).Select(Path.GetFileName), Is.EqualTo(new[] { "Echte Titel (2020).strm" }));
    }

    [Test]
    public void VoegToe_LaatAndereBestandenInDeMapStaan()
    {
        var bib = new StrmBibliotheek(data);
        bib.VoegToe(map, "http://s", "abcdef0123456789", "Film 2020");
        var eigen = Path.Combine(map, "Films", "Film (2020)", "poster.jpg");
        File.WriteAllText(eigen, "x");
        bib.Verwijder(map, "abcdef0123456789");
        Assert.That(File.Exists(eigen), Is.True);
    }
}
