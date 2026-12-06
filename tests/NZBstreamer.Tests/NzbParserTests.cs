using System.Diagnostics;
using System.Text;
using NZBstreamer.Core.Nzb;

namespace NZBstreamer.Tests;

public sealed class NzbParserTests
{
    [Test]
    public void LeestBestandenMetadataGroepenEnSegmenten()
    {
        const string xml = """
            <?xml version="1.0"?>
            <nzb xmlns="http://www.newzbin.com/DTD/2003/nzb">
              <head><meta type="title">Film &amp; extra</meta><meta type="password">geheim</meta></head>
              <file subject='"film.part01.rar" yEnc (1/2)' poster="poster" date="1700000000">
                <groups><group>alt.binaries.film</group><group>alt.binaries.extra</group></groups>
                <segments><segment bytes="12345678901" number="1">&lt;een@example.org&gt;</segment>
                <segment bytes="19" number="2">twee@example.org</segment></segments>
              </file>
              <file subject="film.par2" poster="ander" date="0">
                <segments><segment bytes="10" number="1">par@example.org</segment></segments>
              </file>
            </nzb>
            """;

        var document = Lees(xml);
        Assert.That(document.Bestanden, Has.Count.EqualTo(2));
        var bestand = document.Bestanden[0];

        Assert.Multiple(() =>
        {
            Assert.That(document.Metadata["title"], Is.EqualTo("Film & extra"));
            Assert.That(document.Metadata["password"], Is.EqualTo("geheim"));
            Assert.That(bestand.Onderwerp, Is.EqualTo("\"film.part01.rar\" yEnc (1/2)"));
            Assert.That(bestand.Poster, Is.EqualTo("poster"));
            Assert.That(bestand.Datum, Is.EqualTo(DateTimeOffset.FromUnixTimeSeconds(1700000000)));
            Assert.That(bestand.Groepen, Is.EqualTo(new[] { "alt.binaries.film", "alt.binaries.extra" }));
            Assert.That(bestand.Bestandsnaam, Is.EqualTo("film.part01.rar"));
            Assert.That(bestand.Segmenten[0], Is.EqualTo(new NzbSegment(1, 12345678901, "een@example.org")));
            Assert.That(bestand.TotaleGrootte, Is.EqualTo(12345678920L));
            Assert.That(bestand.OntbrekendeSegmenten, Is.Empty);
            Assert.That(document.Bestanden[1].Bestandsnaam, Is.EqualTo("film.par2"));
        });
    }

    [Test]
    public void AccepteertNzbZonderNamespace()
    {
        var document = Lees("""<nzb><file subject="film.mkv" date="0"/></nzb>""");
        Assert.That(document.Bestanden.Single().Bestandsnaam, Is.EqualTo("film.mkv"));
    }

    [Test]
    public void SorteertSegmentenHoudtEersteDubbelEnMeldtGaten()
    {
        var bestand = Lees("""
            <nzb><file subject="film.mkv" date="0"><segments>
              <segment bytes="4" number="5">vijf</segment>
              <segment bytes="2" number="2">eerste</segment>
              <segment bytes="9" number="2">dubbel</segment>
              <segment bytes="3" number="3">drie</segment>
            </segments></file></nzb>
            """).Bestanden.Single();

        Assert.Multiple(() =>
        {
            Assert.That(bestand.Segmenten.Select(segment => segment.Nummer), Is.EqualTo(new[] { 2, 3, 5 }));
            Assert.That(bestand.Segmenten[0].MessageId, Is.EqualTo("eerste"));
            Assert.That(bestand.TotaleGrootte, Is.EqualTo(9));
            Assert.That(bestand.OntbrekendeSegmenten, Is.EqualTo(new[] { 1, 4 }));
            Assert.That(bestand.OntbrekendeSegmenten[1], Is.EqualTo(4));
        });
    }

    [Test]
    public void ZeerHoogSegmentnummerKanZonderGroteGatenlijst()
    {
        var bestand = Lees("""
            <nzb><file subject="film.mkv" date="0"><segments>
              <segment bytes="1" number="2147483647">laatste</segment>
            </segments></file></nzb>
            """).Bestanden.Single();

        Assert.That(bestand.OntbrekendeSegmenten.Count, Is.EqualTo(int.MaxValue - 1));
        Assert.That(bestand.OntbrekendeSegmenten[^1], Is.EqualTo(int.MaxValue - 1));
    }

    [TestCase("release \"film.part01.rar\" yEnc", "film.part01.rar")]
    [TestCase("bron.nfo release film.part01.rar yEnc (1/50)", "film.part01.rar")]
    [TestCase("&quot;film met spaties.mkv&quot;", "film met spaties.mkv")]
    [TestCase("\"x.mkv\" yEnc (1/50)", "x.mkv")]
    public void HaaltBestandsnaamUitOnderwerp(string onderwerp, string verwacht)
    {
        var bestand = Lees($"<nzb><file subject='{onderwerp}' date='0'/></nzb>").Bestanden.Single();
        Assert.That(bestand.Bestandsnaam, Is.EqualTo(verwacht));
    }

    [Test]
    public void SorteertVolumesNumeriekEnPar2Achteraan()
    {
        var namen = new[]
        {
            "a.par2", "b.part10.rar", "c.7z.010", "a.r01", "a.r00", "b.part2.rar", "a.rar", "c.7z.002"
        };
        var xml = "<nzb>" + string.Concat(namen.Select(naam => $"<file subject='{naam}' date='0'/>")) + "</nzb>";
        var gesorteerd = Lees(xml).Sorteer();

        Assert.That(gesorteerd.Bestanden.Select(bestand => bestand.Bestandsnaam), Is.EqualTo(new[]
        {
            "a.rar", "a.r00", "a.r01", "b.part2.rar", "b.part10.rar", "c.7z.002", "c.7z.010", "a.par2"
        }));
    }

    [TestCase("http")]
    [TestCase("https")]   // zoals nzbindex
    public void AccepteertDocTypeEnNamespaceZoalsInEchteNzbs(string schema)
    {
        var xml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE nzb PUBLIC "-//newzBin//DTD NZB 1.0//EN" "https://www.nzbindex.com/nzb-1.0.dtd">
            <nzb xmlns="{schema}://www.newzbin.com/DTD/2003/nzb">
              <file subject='"film.mkv" yEnc (1/1)' poster="p" date="1700000000">
                <groups><group>a.b.c</group></groups>
                <segments><segment bytes="10" number="1">een@example.org</segment></segments>
              </file>
            </nzb>
            """;
        Assert.That(Lees(xml).Bestanden.Single().Bestandsnaam, Is.EqualTo("film.mkv"));
    }

    [TestCase("<nzb><file></nzb>")]
    [TestCase("<nzb/><nzb/>")]
    [TestCase("<!DOCTYPE nzb [<!ENTITY xxe SYSTEM 'file:///verboden.txt'>]><nzb>&xxe;</nzb>")]
    [TestCase("<!DOCTYPE nzb [<!ENTITY aanval 'inhoud'>]><nzb>&aanval;</nzb>")]
    [TestCase("<nzb xmlns='urn:onbekend'/>")]
    [TestCase("<nzb><file subject='film.mkv' date='ongeldig'/></nzb>")]
    [TestCase("<nzb><file subject='film.mkv' date='0'><segments><segment bytes='1' number='0'>id</segment></segments></file></nzb>")]
    public void WeigertOngeldigeInvoer(string xml)
    {
        Assert.That(() => Lees(xml), Throws.TypeOf<NzbFout>());
    }

    [Test, Category("Prestatie")]
    public void LeestVijfenzeventigduizendSegmentenBinnenEenSeconde()
    {
        const int aantal = 75_000;
        var xml = new StringBuilder("<nzb><file subject='film.mkv' date='0'><segments>");
        for (var nummer = 1; nummer <= aantal; nummer++)
            xml.Append($"<segment bytes='700000' number='{nummer}'>{nummer}@example.org</segment>");
        xml.Append("</segments></file></nzb>");
        using var invoer = new MemoryStream(Encoding.UTF8.GetBytes(xml.ToString()));
        _ = Lees("<nzb/>");

        var start = Stopwatch.GetTimestamp();
        var bestand = NzbParser.Lees(invoer).Bestanden.Single();
        var duur = Stopwatch.GetElapsedTime(start);
        TestContext.Out.WriteLine($"75.000 segmenten in {duur.TotalMilliseconds:F1} ms");

        Assert.Multiple(() =>
        {
            Assert.That(bestand.Segmenten, Has.Count.EqualTo(aantal));
            Assert.That(bestand.TotaleGrootte, Is.EqualTo(52_500_000_000L));
            Assert.That(duur, Is.LessThan(TimeSpan.FromSeconds(1)));
        });
    }

    private static NzbDocument Lees(string xml)
    {
        using var invoer = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return NzbParser.Lees(invoer);
    }
}
