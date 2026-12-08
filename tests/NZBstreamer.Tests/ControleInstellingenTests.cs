using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Tests;

public sealed class ControleInstellingenTests
{
    [Test]
    public void MaxControles_KiestDagOfNachtEnBegrenstOudeOfOngeldigeWaarden()
    {
        var instellingen = new ControleInstellingen(DagGelijktijdigeControles: 6, NachtGelijktijdigeControles: 2);
        Assert.Multiple(() =>
        {
            Assert.That(instellingen.MaxGelijktijdigeControles(new DateTime(2026, 12, 8, 0, 59, 0)), Is.EqualTo(6));
            Assert.That(instellingen.MaxGelijktijdigeControles(new DateTime(2026, 12, 8, 1, 0, 0)), Is.EqualTo(2));
            Assert.That(instellingen.MaxGelijktijdigeControles(new DateTime(2026, 12, 8, 6, 59, 0)), Is.EqualTo(2));
            Assert.That(instellingen.MaxGelijktijdigeControles(new DateTime(2026, 12, 8, 7, 0, 0)), Is.EqualTo(6));
            Assert.That(new ControleInstellingen(NachtGelijktijdigeControles: 0).MaxGelijktijdigeControles(new DateTime(2026, 12, 8, 2, 0, 0)), Is.EqualTo(1));
        });
    }
}

public sealed class WindowsOpstartCommandoTests
{
    [Test]
    public void MaaktEenGequoteCommandoMetEigenDatamap()
    {
        var executable = Path.Combine(Path.GetTempPath(), "NZBstreamer test", "nzbstreamer.exe");
        var dataMap = Path.Combine(Path.GetTempPath(), "NZBstreamer data", "persoonlijk");
        Assert.That(WindowsOpstartCommando.Maak(executable, dataMap), Is.EqualTo($"\"{Path.GetFullPath(executable)}\" --Data \"{Path.GetFullPath(dataMap)}\""));
        Assert.That(WindowsOpstartCommando.Argumenten(dataMap), Is.EqualTo($"--Data \"{Path.GetFullPath(dataMap)}\""));
    }
}
