using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class AantallenTests
{
    private static SpotKop Kop(string id, int categorie, string sub, string poster, string spotter, int urenOud)
        => new(id, "Titel " + id, "", poster, categorie, [sub], 10, DateTimeOffset.UtcNow.AddHours(-urenOud), 7, true, spotter);

    [Test]
    public async Task TeltPerCategorieEnSpotterZonderGeblokkeerde()
    {
        var map = Directory.CreateTempSubdirectory("aantallen").FullName;
        using (var index = new SpotIndex(map))
        {
            await index.BewaarAsync("free.pt", 10, [
                Kop("a@s", 0, "z0", "Piet", "P", 1), Kop("b@s", 0, "z1", "Piet", "P", 2), Kop("c@s", 1, "a0", "Klaas", "K", 3),
                Kop("d@s", 0, "z0", "Klaas", "K", 48), Kop("e@s", 0, "z0", "Spam", "S", 1),
            ], []);
            await index.BlokkeerAsync("S", "Spam", null);
        }
        await using (var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(w => w.UseSetting("Data", map).UseSetting("SpotSyncMinuten", "0")))
        {
            using var client = fabriek.CreateClient();
            var a = await client.GetFromJsonAsync<SpotAantallen>("/api/spots/aantallen");
            Assert.Multiple(() =>
            {
                Assert.That((a!.Beeld, a.Series, a.Muziek, a.Spellen), Is.EqualTo((1, 1, 1, 0)));
                Assert.That(a.Spotters, Is.EqualTo(new[] { new SpotterAantal("Klaas", 2), new SpotterAantal("Piet", 2) }));
            });
        }
        try { Directory.Delete(map, true); } catch (IOException) { }
    }
}
