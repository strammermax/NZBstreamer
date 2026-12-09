using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class VolledigeExportTests
{
    [Test]
    public async Task ExportOpDeEne_ImportOpDeAndereServer()
    {
        var a = Directory.CreateTempSubdirectory("alles-a").FullName;
        var b = Directory.CreateTempSubdirectory("alles-b").FullName;
        new InstellingenOpslag(a).Bewaar(new Instellingen(new VerbindingInstellingen("news.example.org"), Bijnaam: "Jan"), new Geheimen("geheim-news", "geheim-tmdb"));
        using (var index = new SpotIndex(a)) { await index.BlokkeerAsync("Spam1", "spammer", "reclame"); await index.ZetBewaardAsync("x@s", true); }

        byte[] export;
        await using (var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(w => w.UseSetting("Data", a)))
        {
            using var client = fabriek.CreateClient();
            Assert.That((await client.PostAsJsonAsync("/api/instellingen/export", new { wachtwoord = "kort" })).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            export = await (await client.PostAsJsonAsync("/api/instellingen/export", new { wachtwoord = "lang-wachtwoord" })).Content.ReadAsByteArrayAsync();
        }
        Assert.That(System.Text.Encoding.Latin1.GetString(export), Does.Not.Contain("geheim-news").And.Not.Contain("news.example.org"));

        await using (var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(w => w.UseSetting("Data", b)))
        {
            using var client = fabriek.CreateClient();
            var voorbeeld = await client.PostAsJsonAsync("/api/instellen/import/voorbeeld", new { wachtwoord = "lang-wachtwoord", bestand = Convert.ToBase64String(export) });
            Assert.That(voorbeeld.StatusCode, Is.EqualTo(HttpStatusCode.OK), await voorbeeld.Content.ReadAsStringAsync());
            var samenvatting = await voorbeeld.Content.ReadFromJsonAsync<ExportImportVoorbeeld>();
            Assert.That(samenvatting!.Nieuwsserver, Is.True);
            Assert.That(samenvatting.Geheimen, Is.True);
            Assert.That(samenvatting.Accounts, Is.False);
            var fout = await client.PostAsJsonAsync("/api/instellingen/import", new { wachtwoord = "verkeerd!!", bestand = Convert.ToBase64String(export) });
            Assert.That(await fout.Content.ReadAsStringAsync(), Does.Contain("Verkeerd wachtwoord"));
            var goed = await client.PostAsJsonAsync("/api/instellingen/import", new { wachtwoord = "lang-wachtwoord", bestand = Convert.ToBase64String(export) });
            Assert.That(goed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), await goed.Content.ReadAsStringAsync());
        }
        var opslag = new InstellingenOpslag(b);
        Assert.Multiple(() =>
        {
            Assert.That(opslag.LeesInstellingen().Verbindingen.Host, Is.EqualTo("news.example.org"));
            Assert.That(opslag.LeesInstellingen().Bijnaam, Is.EqualTo("Jan"));
            Assert.That(opslag.LeesGeheimen().NewsWachtwoord, Is.EqualTo("geheim-news"));
            Assert.That(opslag.LeesGeheimen().TmdbSleutel, Is.EqualTo("geheim-tmdb"));
        });
        using (var index = new SpotIndex(b))
        {
            Assert.That(index.Blokkades().Single().SpotterId, Is.EqualTo("Spam1"));
            Assert.That(index.Bewaard(), Is.EqualTo(new[] { "x@s" }));
        }
        try { Directory.Delete(a, true); Directory.Delete(b, true); } catch (IOException) { }
    }
}
