using NZBstreamer.Core.Bibliotheek;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class AutoBibliotheekTests
{
    private const long Gb = 1L << 30;
    private string data = "", map = "";
    [SetUp] public void Maak() { data = Directory.CreateTempSubdirectory("auto-data").FullName; map = Directory.CreateTempSubdirectory("auto-map").FullName; }
    [TearDown] public void Ruim() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); foreach (var d in new[] { data, map }) try { Directory.Delete(d, true); } catch (IOException) { } }

    private static SpotKop Kop(string id, string titel, long grootte, int dagenOud, int cat = 0)
        => new(id, titel, "", "p", cat, ["a9"], grootte, DateTimeOffset.UtcNow.AddDays(-dagenOud), 7, true, "S");

    private BibliotheekInstellingen Inst(bool auto = true, int dagen = 14, int max = 10) => new(map, "http://s:8100", auto, dagen, max);

    [Test]
    public async Task VoegtBesteVersieToe_NietTeOud_NietDubbel()
    {
        using var index = new SpotIndex(data);
        await index.BewaarAsync("free.pt", 10, [
            Kop("dune1080@s", "Dune 2021 1080p", 4 * Gb, 1),
            Kop("dune2160@s", "Dune 2021 2160p", 50 * Gb, 2),
            Kop("oud@s", "Oude Film 1999 1080p", 4 * Gb, 30),
            Kop("muziek@s", "Album 2020", 1 * Gb, 1, cat: 1),
        ], []);
        var bib = new StrmBibliotheek(data);
        var auto = new AutoBibliotheek(index, bib);
        var gehaald = new List<string>();
        Task<string?> Haal(string mid, CancellationToken _) { gehaald.Add(mid); return Task.FromResult<string?>(mid.StartsWith("dune") ? "abcdef0123456789" : null); }

        var u = await auto.RondeAsync(Inst(), new ReleaseVoorkeur(MaxResolutie: 1080), Haal);
        Assert.Multiple(() =>
        {
            Assert.That(u.Toegevoegd, Is.EqualTo(1));
            Assert.That(gehaald, Is.EqualTo(new[] { "dune1080@s" }), "beste versie binnen de voorkeur; oude film en muziek niet");
            Assert.That(bib.Lijst().Single().Automatisch, Is.True);
            Assert.That(File.Exists(Path.Combine(map, "Films", "Dune (2021)", "Dune (2021).strm")), Is.True);
        });

        gehaald.Clear();
        u = await auto.RondeAsync(Inst(), new ReleaseVoorkeur(MaxResolutie: 1080), Haal);
        Assert.That(gehaald, Is.Empty, "staat er al in");
        Assert.That(u.Toegevoegd, Is.Zero);
    }

    [Test]
    public async Task UitGezet_VoegtNietsToe_MaarRuimtWelOp()
    {
        using var index = new SpotIndex(data);
        await index.BewaarAsync("free.pt", 10, [Kop("a@s", "Film 2020 1080p", Gb, 1)], []);
        var bib = new StrmBibliotheek(data);
        bib.VoegToe(map, "http://s", "1111111111111111", "Hand 2020", automatisch: false);
        bib.VoegToe(map, "http://s", "2222222222222222", "Auto 2020", groep: "auto|2020", automatisch: true);
        // Met een periode van 1 dag en een item van "nu" ruimt hij niets op; zet de klok niet, maar test de grens via 0 dagen niet mogelijk (min 1).
        var u = await new AutoBibliotheek(index, bib).RondeAsync(Inst(auto: false, dagen: 1), new ReleaseVoorkeur(),
            (_, _) => throw new AssertionException("mag niet ophalen"));
        Assert.Multiple(() =>
        {
            Assert.That(u.Toegevoegd, Is.Zero);
            Assert.That(u.Verwijderd, Is.Zero);
            Assert.That(bib.Lijst(), Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task MaxPerRonde_WordtGerespecteerd()
    {
        using var index = new SpotIndex(data);
        await index.BewaarAsync("free.pt", 10, Enumerable.Range(1, 5).Select(i => Kop($"f{i}@s", $"Film Nummer{i} 2020 1080p", Gb, 1)).ToList(), []);
        var bib = new StrmBibliotheek(data);
        var n = 0;
        var u = await new AutoBibliotheek(index, bib).RondeAsync(Inst(max: 2), new ReleaseVoorkeur(),
            (_, _) => Task.FromResult<string?>($"{++n:x16}"));
        Assert.That(u.Toegevoegd, Is.EqualTo(2));
        Assert.That(bib.Lijst(), Has.Count.EqualTo(2));
    }

    private sealed class Klok(DateTimeOffset nu) : TimeProvider { public override DateTimeOffset GetUtcNow() => nu; }

    [Test]
    public async Task OudeAutomatischeItems_Verdwijnen_HandmatigeBlijven()
    {
        using var index = new SpotIndex(data);
        var bib = new StrmBibliotheek(data);
        bib.VoegToe(map, "http://s", "1111111111111111", "Hand 2020", automatisch: false);
        bib.VoegToe(map, "http://s", "2222222222222222", "Auto 2020", groep: "auto|2020", automatisch: true);
        var over20dagen = new Klok(DateTimeOffset.UtcNow.AddDays(20));
        var u = await new AutoBibliotheek(index, bib, over20dagen).RondeAsync(Inst(auto: false, dagen: 14), new ReleaseVoorkeur(),
            (_, _) => throw new AssertionException("mag niet ophalen"));
        Assert.Multiple(() =>
        {
            Assert.That(u.Verwijderd, Is.EqualTo(1));
            Assert.That(bib.Lijst().Single().NzbId, Is.EqualTo("1111111111111111"));
            Assert.That(File.Exists(Path.Combine(map, "Films", "Auto (2020)", "Auto (2020).strm")), Is.False);
        });
    }
}
