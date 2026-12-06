using NZBstreamer.Core.Rar;

namespace NZBstreamer.Tests;

public class WachtwoordKandidatenTests
{
    [TestCase("Wachtwoord: geheim123", "geheim123")]
    [TestCase("[b]Password[/b] = \"Abc!x\"", "Abc!x")]
    [TestCase("ww: sP0t.<br>Veel plezier", "sP0t")]
    [TestCase("Het wachtwoord is: Kaas&amp;Ei", "Kaas&Ei")]
    [TestCase("pw - hallo", "hallo")]
    public void VindtWachtwoord(string tekst, string verwacht)
        => Assert.That(WachtwoordKandidaten.UitTekst(tekst), Has.Member(verwacht));

    [TestCase("Wachtwoord: geen")]
    [TestCase("password: none")]
    [TestCase("x264: crf=18:preset=slow")]
    [TestCase("")]
    public void NegeertGeenWachtwoord(string tekst)
        => Assert.That(WachtwoordKandidaten.UitTekst(tekst), Is.Empty);

    [Test]
    public void Maak_VolgordeZonderDubbelenMetMaximum()
    {
        var lijst = WachtwoordKandidaten.Maak(["eigen", null, " "], ["meta", "eigen"], Enumerable.Range(0, 20).Select(i => $"k{i}"));
        Assert.Multiple(() =>
        {
            Assert.That(lijst.Take(2), Is.EqualTo(new[] { "eigen", "meta" }));
            Assert.That(lijst, Has.Count.EqualTo(WachtwoordKandidaten.Maximum));
        });
    }
}
