using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Rar;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class WachtwoordBoekTests
{
    private string map = "";

    [SetUp] public void Begin() => map = Path.Combine(Path.GetTempPath(), "nzbs-ww-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void Einde()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
    }

    [Test]
    public void Kandidaten_VolgordeAfzenderSoortDanAfzenderDanEigenDanVaakst()
    {
        var boek = new WachtwoordBoek(map);
        boek.Werkte("vaak", "Ander", 1);
        boek.Werkte("vaak", "Nog een", 2);
        boek.Werkte("vaak", "Derde", 3);
        boek.VoegToe("mijn");
        boek.Werkte("afzender", "Jan", 1);
        boek.Werkte("afzender-film", "Jan", 0);

        Assert.That(boek.Kandidaten("Jan", 0, 10), Is.EqualTo(new[] { "afzender-film", "afzender", "mijn", "vaak" }));
        Assert.That(boek.Kandidaten(null, null, 10), Is.EqualTo(new[] { "mijn", "vaak", "afzender", "afzender-film" }).Or.EqualTo(new[] { "mijn", "vaak", "afzender-film", "afzender" }));
        Assert.That(boek.Kandidaten("Jan", 0, 2), Has.Count.EqualTo(2));
    }

    [Test]
    public void Werkte_TeltOpEnLijstToontHet()
    {
        var boek = new WachtwoordBoek(map);
        boek.Werkte("geheim", "Jan", 0);
        boek.Werkte("geheim", "Jan", 0);
        boek.Werkte("  ", "Jan", 0);                                   // leeg telt niet
        var rij = boek.Lijst().Single();
        Assert.Multiple(() =>
        {
            Assert.That(rij.Wachtwoord, Is.EqualTo("geheim"));
            Assert.That(rij.Afzender, Is.EqualTo("Jan"));
            Assert.That(rij.Categorie, Is.EqualTo(0));
            Assert.That(rij.Keren, Is.EqualTo(2));
            Assert.That(rij.Eigen, Is.False);
        });
        Assert.That(boek.Verwijder("geheim", "Piet"), Is.False);
        Assert.That(boek.Verwijder("geheim", null), Is.True);
        Assert.That(boek.Lijst(), Is.Empty);
    }

    [Test]
    public async Task BekendeWachtwoorden_ViaSpotEnMaarEenKeerTellen()
    {
        using var index = new SpotIndex(map);
        await index.BewaarAsync("free.pt", 10, [new SpotKop("1@s", "Film 2020", "", "Jan", 0, ["a9"], 1, DateTimeOffset.UtcNow, 7, true, "S")], []);
        await index.ZetNzbSpotAsync("nzb1", "1@s");
        var boek = new WachtwoordBoek(map);
        var inst = new WachtwoordInstellingen();
        var bekend = new BekendeWachtwoorden(boek, index, () => inst);

        bekend.Werkte("nzb1", "abc");
        bekend.Werkte("nzb1", "abc");                                 // tweede Range-aanvraag
        Assert.That(boek.Lijst().Single().Keren, Is.EqualTo(1));
        Assert.That(boek.Lijst().Single().Afzender, Is.EqualTo("Jan"));
        Assert.That(bekend.Voor("nzb1"), Is.EqualTo(new[] { "abc" }));

        inst = new WachtwoordInstellingen(Aan: false);
        Assert.That(bekend.Voor("nzb1"), Is.Empty);
    }

    [Test]
    public async Task Api_ToevoegenLijstVerwijderenEnInstellingen()
    {
        await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
        using var client = fabriek.CreateClient();

        using (var fout = await client.PostAsJsonAsync("/api/wachtwoorden", new { wachtwoord = "" })) Assert.That(fout.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using (var ok = await client.PostAsJsonAsync("/api/wachtwoorden", new { wachtwoord = "a&b c" })) Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var lijst = await client.GetFromJsonAsync<JsonElement>("/api/wachtwoorden");
        Assert.Multiple(() =>
        {
            Assert.That(lijst[0].GetProperty("wachtwoord").GetString(), Is.EqualTo("a&b c"));
            Assert.That(lijst[0].GetProperty("eigen").GetBoolean(), Is.True);
            Assert.That(lijst[0].GetProperty("afzender").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
        using (var weg = await client.DeleteAsync("/api/wachtwoorden?wachtwoord=" + Uri.EscapeDataString("a&b c"))) Assert.That(weg.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        using (var weer = await client.DeleteAsync("/api/wachtwoorden?wachtwoord=x")) Assert.That(weer.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        var inst = await client.GetFromJsonAsync<JsonElement>("/api/instellingen/wachtwoorden");
        Assert.That(inst.GetProperty("maxKandidaten").GetInt32(), Is.EqualTo(10));
        using (var slecht = await client.PutAsJsonAsync("/api/instellingen/wachtwoorden", new { aan = true, maxKandidaten = 99 })) Assert.That(slecht.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using (var goed = await client.PutAsJsonAsync("/api/instellingen/wachtwoorden", new { aan = false, maxKandidaten = 5 })) Assert.That(goed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        inst = await client.GetFromJsonAsync<JsonElement>("/api/instellingen/wachtwoorden");
        Assert.That(inst.GetProperty("aan").GetBoolean(), Is.False);
    }
}
