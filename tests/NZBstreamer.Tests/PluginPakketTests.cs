using System.IO.Compression;
using System.Text;
using System.Text.Json;
using NZBstreamer.Core.Plugins;

namespace NZBstreamer.Tests;

public class PluginPakketTests
{
    private string data = "";
    [SetUp] public void Maak() => data = Directory.CreateTempSubdirectory("pakket").FullName;
    [TearDown] public void Ruim() { try { Directory.Delete(data, true); } catch (IOException) { } }

    private static string Manifest(string id = "demo", string versie = "1.0.0", string programma = "demo") =>
        $$"""{"id":"{{id}}","naam":"Demo","versie":"{{versie}}","programma":"{{programma}}","instellingen":[{"sleutel":"naam","soort":"tekst","label":"Naam"}]}""";

    private static MemoryStream Zip(params (string Naam, string Inhoud)[] bestanden)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (naam, inhoud) in bestanden)
            {
                using var s = z.CreateEntry(naam).Open();
                s.Write(Encoding.UTF8.GetBytes(inhoud));
            }
        ms.Position = 0;
        return ms;
    }

    private string Tmp => Path.Combine(data, "plugin-tmp");

    [Test]
    public void PadBuitenDeMap_WordtGeweigerd()
    {
        var e = Assert.ThrowsAsync<PluginPakketFout>(() => PluginPakket.UitpakkenAsync(Zip(("plugin.json", Manifest()), ("demo", "x"), ("../../kwaad.txt", "x")), Tmp));
        Assert.That(e!.Message, Does.Contain("ongeldig pad"));
        Assert.That(File.Exists(Path.Combine(data, "kwaad.txt")), Is.False);
        Assert.That(Directory.GetDirectories(Tmp), Is.Empty, "halve uitpak opgeruimd");
    }

    [Test]
    public void ZonderManifest_OfZonderProgramma_OfGeenZip()
    {
        Assert.That(Assert.ThrowsAsync<PluginPakketFout>(() => PluginPakket.UitpakkenAsync(Zip(("demo", "x")), Tmp))!.Message, Does.Contain("plugin.json ontbreekt"));
        Assert.That(Assert.ThrowsAsync<PluginPakketFout>(() => PluginPakket.UitpakkenAsync(Zip(("plugin.json", Manifest())), Tmp))!.Message, Does.Contain("staat niet in het pakket"));
        Assert.That(Assert.ThrowsAsync<PluginPakketFout>(() => PluginPakket.UitpakkenAsync(Zip(("plugin.json", Manifest(id: "Fout!")), ("demo", "x")), Tmp))!.Message, Does.Contain("kleine letters"));
        Assert.That(Assert.ThrowsAsync<PluginPakketFout>(() => PluginPakket.UitpakkenAsync(new MemoryStream("geen zip"u8.ToArray()), Tmp))!.Message, Does.Contain("geen geldig ZIP"));
    }

    [Test]
    public async Task ManifestInEenSubmap_WordtGevonden()
    {
        var (map, m) = await PluginPakket.UitpakkenAsync(Zip(("demo-1.0/plugin.json", Manifest()), ("demo-1.0/demo", "x"), ("demo-1.0/lib/a.dll", "y")), Tmp);
        Assert.That(m.Id, Is.EqualTo("demo"));
        Assert.That(File.Exists(Path.Combine(map, "lib", "a.dll")), Is.True);
    }

    [Test]
    public async Task Installeren_Upgraden_Verwijderen()
    {
        await using var beheer = new PluginBeheer(data, () => "http://127.0.0.1:1");
        var opslag = new PluginInstellingen(data);

        var u = await beheer.InstalleerAsync(Zip(("plugin.json", Manifest()), ("demo", "v1"), ("oud.txt", "weg na upgrade")), starten: false);
        Assert.That(u.VorigeVersie, Is.Null);
        var m = PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins.Single();
        Assert.That(opslag.Bewaar(m, new() { ["naam"] = JsonDocument.Parse("\"Jan\"").RootElement }), Is.Empty);
        Directory.CreateDirectory(Path.Combine(data, "plugin-data", "demo"));

        u = await beheer.InstalleerAsync(Zip(("plugin.json", Manifest(versie: "2.0.0")), ("demo", "v2")), starten: false);
        Assert.Multiple(() =>
        {
            Assert.That(u.VorigeVersie, Is.EqualTo("1.0.0"));
            Assert.That(u.Plugin.Versie, Is.EqualTo("2.0.0"));
            Assert.That(File.ReadAllText(Path.Combine(data, "plugins", "demo", "demo")), Is.EqualTo("v2"));
            Assert.That(File.Exists(Path.Combine(data, "plugins", "demo", "oud.txt")), Is.False, "oude bestanden weg");
            Assert.That(opslag.VoorPlugin(m)["naam"].GetString(), Is.EqualTo("Jan"), "instellingen blijven bij een upgrade");
        });

        Assert.That(await beheer.VerwijderAsync("demo", metGegevens: false), Is.True);
        Assert.That(Directory.Exists(Path.Combine(data, "plugins", "demo")), Is.False);
        Assert.That(Directory.Exists(Path.Combine(data, "plugin-data", "demo")), Is.True, "gegevens blijven zonder ?gegevens");
        Assert.That(await beheer.VerwijderAsync("demo", false), Is.False);
        Assert.That(await beheer.VerwijderAsync("../plugins", false), Is.False, "geen paden als id");
    }
}

public class PluginExportTests
{
    [Test]
    public void ExportImport_MetGoedEnFoutWachtwoord()
    {
        var a = Directory.CreateTempSubdirectory("exp-a").FullName;
        var b = Directory.CreateTempSubdirectory("exp-b").FullName;
        try
        {
            var m = new PluginManifest("demo", "Demo", "1", "demo", Instellingen: [new("naam", "tekst", "Naam"), new("sleutel", "geheim", "Sleutel")]);
            var bron = new PluginInstellingen(a);
            Assert.That(bron.Bewaar(m, new() { ["naam"] = JsonDocument.Parse("\"Jan\"").RootElement, ["sleutel"] = JsonDocument.Parse("\"g3h31m\"").RootElement }), Is.Empty);
            var export = bron.Exporteer("lang-wachtwoord");
            Assert.That(System.Text.Encoding.UTF8.GetString(export), Does.Not.Contain("g3h31m").And.Not.Contain("Jan"), "versleuteld");

            var doel = new PluginInstellingen(b);
            Assert.That(Assert.Throws<PluginPakketFout>(() => doel.Importeer(export, "verkeerd!!"))!.Message, Does.Contain("Verkeerd wachtwoord"));
            Assert.That(PluginInstellingen.ExporteerIds(export, "lang-wachtwoord"), Is.EqualTo(new[] { "demo" }));
            var gefilterd = new PluginInstellingen(Path.Combine(b, "gefilterd"));
            Assert.That(gefilterd.Importeer(export, "lang-wachtwoord", new HashSet<string>()), Is.Empty);
            Assert.That(gefilterd.HeeftOpgeslagen("demo"), Is.False, "niet geselecteerde plugininstellingen worden overgeslagen");
            export[^1] ^= 1;
            Assert.Throws<PluginPakketFout>(() => doel.Importeer(export, "lang-wachtwoord"), "beschadigd");
            export[^1] ^= 1;
            Assert.That(doel.Importeer(export, "lang-wachtwoord"), Is.EqualTo(new[] { "demo" }));
            var w = doel.VoorPlugin(m);
            Assert.That(w["naam"].GetString(), Is.EqualTo("Jan"));
            Assert.That(w["sleutel"].GetString(), Is.EqualTo("g3h31m"));
            Assert.Throws<PluginPakketFout>(() => doel.Importeer("rommel"u8.ToArray(), "x"));
        }
        finally { Directory.Delete(a, true); Directory.Delete(b, true); }
    }
}
