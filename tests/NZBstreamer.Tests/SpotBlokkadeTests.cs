using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotBlokkadeTests
{
    private string map = "";

    [SetUp] public void Begin() => map = Path.Combine(Path.GetTempPath(), "nzbs-blok-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void Einde()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
    }

    private static SpotKop Kop(string id, string spotter) =>
        new(id, "Film " + id, "", "Naam", 0, ["a9"], 1000, DateTimeOffset.UtcNow, 7, true, spotter);

    [Test]
    public async Task Blokkeren_VerbergtSpotsEnReacties_DeblokkerenZetTerug()
    {
        using var index = new SpotIndex(map);
        await index.BewaarAsync("free.pt", 10, [Kop("1@s", "Goed"), Kop("2@s", "Slecht")], []);
        await index.BewaarReactiesAsync("free.usenet", 5, [
            (new Reactie("r1@s", "a", DateTimeOffset.UtcNow, 8, null, true, "Goed"), "1@s"),
            (new Reactie("r2@s", "b", DateTimeOffset.UtcNow, 1, null, true, "Slecht"), "1@s"),
        ]);

        await index.ZetReactieAsync(new Reactie("r2@s", "b", DateTimeOffset.UtcNow, 1, "slecht", true, "Slecht"));   // spotter-id komt met de tekst
        await index.BlokkeerAsync("Slecht", "Naam", "spam");

        Assert.Multiple(() =>
        {
            Assert.That(index.Zoek(new SpotZoekVraag()).Spots.Select(s => s.MessageId), Is.EqualTo(new[] { "1@s" }));
            Assert.That(index.Reacties("1@s").Select(r => r.MessageId), Is.EqualTo(new[] { "r1@s" }));
            Assert.That(index.Blokkades().Single().Reden, Is.EqualTo("spam"));
            Assert.That(index.Zoek(new SpotZoekVraag()).Spots[0].Reacties, Is.EqualTo(1), "geblokkeerde telt niet mee");
        });

        Assert.That(await index.DeblokkeerAsync("Slecht"), Is.True);
        Assert.That(await index.DeblokkeerAsync("Slecht"), Is.False);
        Assert.That(index.Zoek(new SpotZoekVraag()).Totaal, Is.EqualTo(2));
    }

    [Test]
    public async Task Verbergen_HaaltSpotUitZoeken()
    {
        using var index = new SpotIndex(map);
        await index.BewaarAsync("free.pt", 10, [Kop("1@s", "A"), Kop("2@s", "A")], []);
        await index.VerbergAsync("<2@s>", "uitvoerbaar bestand");
        Assert.That(index.Zoek(new SpotZoekVraag()).Spots.Select(s => s.MessageId), Is.EqualTo(new[] { "1@s" }));
    }

    [TestCase("film.mkv", false)]
    [TestCase("film.part01.rar", false)]
    [TestCase("Setup.EXE", true)]
    [TestCase("codec.scr", true)]
    [TestCase("film.mkv.lnk", true)]
    public void HeeftUitvoerbaar(string naam, bool verwacht) =>
        Assert.That(SpotIndex.HeeftUitvoerbaar(["film.nfo", naam]), Is.EqualTo(verwacht));

    [Test]
    public async Task Api_BlokkerenLijstEnOpheffen()
    {
        await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
        using var client = fabriek.CreateClient();

        using (var fout = await client.PostAsJsonAsync("/api/spots/geblokkeerd", new { spotterId = " " }))
            Assert.That(fout.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using (var ok = await client.PostAsJsonAsync("/api/spots/geblokkeerd", new { spotterId = "AbC", poster = "Naam", reden = "spam" }))
            Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        var lijst = await client.GetFromJsonAsync<JsonElement>("/api/spots/geblokkeerd");
        Assert.That(lijst[0].GetProperty("spotterId").GetString(), Is.EqualTo("AbC"));

        using (var weg = await client.DeleteAsync("/api/spots/geblokkeerd/AbC")) Assert.That(weg.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        using (var nogmaals = await client.DeleteAsync("/api/spots/geblokkeerd/AbC")) Assert.That(nogmaals.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task WachtwoordTekst_UitBeschrijvingEnReacties()
    {
        using var index = new SpotIndex(map);
        var vl = new SpotVoorlader(index, new AfbeeldingCache(Path.Combine(map, "img"), () => null!, () => null!, () => null), () => null!, () => null!);
        Assert.That(vl.WachtwoordTekst("nzb1"), Is.Null, "NZB komt niet uit een spot");

        await index.BewaarAsync("free.pt", 10, [Kop("1@s", "A")], []);
        await index.ZetDetailAsync("1@s", """{"messageId":"1@s","titel":"t","beschrijving":"Mooie film, ww: Eerste","tag":"","poster":"p","categorie":0,"subCats":[],"grootte":1,"nzb":[],"afbeelding":[],"geverifieerd":true,"datum":"2026-01-01T00:00:00+00:00"}""");
        await index.BewaarReactiesAsync("free.usenet", 5, [(new Reactie("r1@s", "a", DateTimeOffset.UtcNow, 0, null, true, null), "1@s")]);
        await index.ZetReactieAsync(new Reactie("r1@s", "a", DateTimeOffset.UtcNow, 0, "Password: TheOG", true, "X"));
        await index.ZetNzbSpotAsync("nzb1", "<1@s>");

        var kandidaten = NZBstreamer.Core.Rar.WachtwoordKandidaten.Maak(NZBstreamer.Core.Rar.WachtwoordKandidaten.UitTekst(vl.WachtwoordTekst("nzb1")));
        Assert.That(kandidaten, Is.EqualTo(new[] { "Eerste", "TheOG" }));

        await index.BlokkeerAsync("X", null, null);
        Assert.That(NZBstreamer.Core.Rar.WachtwoordKandidaten.UitTekst(vl.WachtwoordTekst("nzb1")), Is.EqualTo(new[] { "Eerste" }), "geblokkeerde reactie telt niet");
    }
}
