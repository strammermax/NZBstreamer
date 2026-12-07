using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class BewaardFilterTests
{
    [Test]
    public async Task ZonderAccounts_ToontBewaardAlleenBewaardeSpots()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzbs-bewaard-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var index = new SpotIndex(map))
            {
                SpotKop Spot(string id) => new(id, "Titel " + id, "", "p", 0, ["a9"], 1000, DateTimeOffset.UtcNow, 7, true, "S");
                await index.BewaarAsync("free.pt", 10, [Spot("1@s"), Spot("2@s")], []);
                await index.ZetBewaardAsync("2@s", true);
            }
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
            using var client = fabriek.CreateClient();

            var antwoord = await client.GetStringAsync("/api/spots?bewaard=true");

            Assert.That(antwoord, Does.Contain("\"totaal\":1").And.Contain("2@s").And.Not.Contain("1@s"));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(map, true); } catch (IOException) { } }
    }
}
