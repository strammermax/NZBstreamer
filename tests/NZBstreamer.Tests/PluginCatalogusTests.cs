using NZBstreamer.Core.Plugins;

namespace NZBstreamer.Tests;

public class PluginCatalogusTests
{
    private string map = "";

    [SetUp]
    public void Maak() => map = Directory.CreateTempSubdirectory("nzbs-plugins-").FullName;

    [TearDown]
    public void Ruim() => Directory.Delete(map, true);

    private void Plugin(string dir, string json)
    {
        Directory.CreateDirectory(Path.Combine(map, dir));
        File.WriteAllText(Path.Combine(map, dir, "plugin.json"), json);
    }

    [Test]
    public void GeldigePlugin_WordtGelezen()
    {
        Plugin("ondertitels", """{ "id": "ondertitels", "naam": "Ondertitels", "versie": "1.0.0", "programma": "ondertitels" }""");
        var (plugins, fouten) = PluginCatalogus.Lees(map);
        Assert.Multiple(() =>
        {
            Assert.That(fouten, Is.Empty);
            Assert.That(plugins.Single().Naam, Is.EqualTo("Ondertitels"));
        });
    }

    [TestCase("""{ "id": "anders", "naam": "X", "versie": "1", "programma": "x" }""", TestName = "Id wijkt af van map")]
    [TestCase("""{ "id": "p", "naam": "X", "versie": "1", "programma": "../../bin/sh" }""", TestName = "Programma buiten de map")]
    [TestCase("""{ kapot""", TestName = "Ongeldige JSON")]
    public void OngeldigePlugin_WordtOvergeslagen(string json)
    {
        Plugin("p", json);
        var (plugins, fouten) = PluginCatalogus.Lees(map);
        Assert.Multiple(() =>
        {
            Assert.That(plugins, Is.Empty);
            Assert.That(fouten, Has.Count.EqualTo(1));
        });
    }
}
