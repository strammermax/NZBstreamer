extern alias boeken;
using BoekHulp=boeken::NZBstreamer.Plugins.Boekenlezer.BoekHulp;

namespace NZBstreamer.Tests;

public sealed class BoekenlezerTests
{
    [Test]
    public void SorteertPaginasNatuurlijkEnWeertDubbeleNamen()
    {
        Assert.That(BoekHulp.SorteerPaginaNamen(["10.jpg","2.jpg","1.png","2.JPG"]),Is.EqualTo(["1.png","2.jpg","10.jpg"]));
    }

    [TestCase(new byte[]{0xFF,0xD8,0xFF},"image/jpeg")]
    [TestCase(new byte[]{0x89,0x50,0x4E,0x47,0x0D,0x0A,0x1A,0x0A},"image/png")]
    [TestCase(new byte[]{1,2,3},null)]
    public void ControleertKopVanStripAfbeelding(byte[] bytes,string? mime)
    {
        Assert.That(BoekHulp.AfbeeldingMime(bytes),Is.EqualTo(mime));
    }
}
