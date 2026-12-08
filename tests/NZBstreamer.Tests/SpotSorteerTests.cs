using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotSorteerTests
{
    private string map = "";
    private SpotIndex index = null!;

    private static SpotKop Kop(string id, string titel, string poster, long grootte, int dagenOud)
        => new(id, titel, "", poster, 0, ["a9"], grootte, DateTimeOffset.UtcNow.AddDays(-dagenOud), 7, true, "S");

    [SetUp]
    public async Task Maak()
    {
        map = Directory.CreateTempSubdirectory("sorteer").FullName;
        index = new SpotIndex(map);
        await index.BewaarAsync("free.pt", 10, [
            Kop("a@s", "beta Film 2005", "Klaas", 30, 1),
            Kop("b@s", "Alfa Film 2008", "Piet", 10, 2),
            Kop("c@s", "Gamma Piet 2012", "anna", 20, 3),
        ], []);
    }

    [TearDown] public void Ruim() { index.Dispose(); Directory.Delete(map, true); }

    private string Ids(SpotZoekVraag v) => string.Concat(index.Zoek(v).Spots.Select(s => s.MessageId[..1]));

    [TestCase(null, null, "abc")]
    [TestCase("datum", true, "cba")]
    [TestCase("titel", null, "bac")]
    [TestCase("titel", false, "cab")]
    [TestCase("grootte", null, "acb")]
    [TestCase("afzender", null, "cab")]
    [TestCase("score", null, "abc")]
    [TestCase("; DROP TABLE spots", null, "abc")]
    public void Sorteren(string? sorteer, bool? oplopend, string verwacht)
    {
        Assert.That(Ids(new SpotZoekVraag(Sorteer: sorteer, Oplopend: oplopend)), Is.EqualTo(verwacht));
        Assert.That(Ids(new SpotZoekVraag(Sorteer: sorteer, Oplopend: oplopend, Gegroepeerd: true)), Is.EqualTo(verwacht));
    }

    [Test]
    public void ZoekenPerVeld_EnOpJaar() => Assert.Multiple(() =>
    {
        Assert.That(Ids(new SpotZoekVraag("piet")), Is.EqualTo("bc"), "overal");
        Assert.That(Ids(new SpotZoekVraag("piet", Veld: "titel")), Is.EqualTo("c"));
        Assert.That(Ids(new SpotZoekVraag("piet", Veld: "spotter")), Is.EqualTo("b"));
        Assert.That(Ids(new SpotZoekVraag(Jaar: "2008")), Is.EqualTo("b"));
        Assert.That(Ids(new SpotZoekVraag(Jaar: "2005-2010")), Is.EqualTo("ab"));
        Assert.That(Ids(new SpotZoekVraag("film", Jaar: "2008-2012")), Is.EqualTo("b"));
        Assert.That(Ids(new SpotZoekVraag(Jaar: "onzin\" OR 1")), Is.EqualTo("abc"), "ongeldig jaar telt niet");
    });

    [Test]
    public async Task FiltertOpMinimumCijfer()
    {
        await index.BewaarReactiesAsync("free.pt",10,[(new Reactie("r1@s","Klaas",DateTimeOffset.UtcNow,8,null,true,"r1"),"a@s")]);
        Assert.That(Ids(new SpotZoekVraag(MinimumCijfer:7.5)),Is.EqualTo("a"));
        Assert.That(index.Zoek(new SpotZoekVraag(MinimumCijfer:11)).Totaal,Is.EqualTo(3),"ongeldige grens wordt genegeerd");
    }
}
