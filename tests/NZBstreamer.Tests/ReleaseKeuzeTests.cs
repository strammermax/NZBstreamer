using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class ReleaseKeuzeTests
{
    private const long Gb = 1024L * 1024 * 1024;

    private static SpotRij Rij(string id, string titel, long gb = 5, double? waardering = null, int reacties = 0, int dagen = 0) =>
        new(id, titel, "", "p", 0, ["a9"], gb * Gb, DateTimeOffset.UtcNow.AddDays(-dagen), "S", reacties, waardering);

    private static readonly SpotRij[] Dune =
    [
        Rij("720", "Dune 2021 720p x264", 2),
        Rij("1080", "Dune 2021 1080p BluRay x264", 10),
        Rij("1080h", "Dune 2021 1080p WEB x265", 4),
        Rij("2160", "Dune 2021 2160p Remux HEVC", 60),
    ];

    [Test] public void Standaard_HoogsteResolutie() =>
        Assert.That(ReleaseKeuze.Kies(Dune, new ReleaseVoorkeur())!.MessageId, Is.EqualTo("2160"));

    [Test] public void MaxResolutie_EnCodecvoorkeur() =>
        Assert.That(ReleaseKeuze.Kies(Dune, new ReleaseVoorkeur(1080, "H.265"))!.MessageId, Is.EqualTo("1080h"));

    [Test] public void MaxGrootte_LaatGroteVallen() =>
        Assert.That(ReleaseKeuze.Kies(Dune, new ReleaseVoorkeur(2160, null, 8))!.MessageId, Is.EqualTo("1080h"));

    [Test] public void NietsPast_GeeftNull() =>
        Assert.That(ReleaseKeuze.Kies(Dune, new ReleaseVoorkeur(2160, null, 1)), Is.Null);

    [Test]
    public void GelijkeKwaliteit_WaarderingDanReactiesDanNieuwste()
    {
        SpotRij[] v = [Rij("a", "X 2020 1080p", waardering: 4), Rij("b", "X 2020 1080p"), Rij("c", "X 2020 1080p", waardering: 8, dagen: 5)];
        Assert.That(ReleaseKeuze.Kies(v, new ReleaseVoorkeur())!.MessageId, Is.EqualTo("c"));
        SpotRij[] w = [Rij("oud", "X 2020 1080p", reacties: 3, dagen: 9), Rij("nieuw", "X 2020 1080p", dagen: 1)];
        Assert.That(ReleaseKeuze.Kies(w, new ReleaseVoorkeur())!.MessageId, Is.EqualTo("oud"));
    }

    [Test]
    public async Task Api_VoorkeurOpslaanEnBesteKiezen()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzbs-keuze-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var index = new SpotIndex(map))
                await index.BewaarAsync("free.pt", 10, [
                    new SpotKop("1@s", "Dune 2021 1080p", "", "p", 0, ["a9"], 4 * Gb, DateTimeOffset.UtcNow, 7, true, "S"),
                    new SpotKop("2@s", "Dune 2021 2160p", "", "p", 0, ["a9"], 50 * Gb, DateTimeOffset.UtcNow, 7, true, "S"),
                ], []);
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
            using var client = fabriek.CreateClient();

            var beste = await client.GetFromJsonAsync<JsonElement>("/api/spots/beste?groep=" + Uri.EscapeDataString("dune|2021"));
            Assert.That(beste.GetProperty("messageId").GetString(), Is.EqualTo("2@s"));

            using (var fout = await client.PutAsJsonAsync("/api/instellingen/release", new { maxResolutie = 999 }))
                Assert.That(fout.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            using (var ok = await client.PutAsJsonAsync("/api/instellingen/release", new { maxResolutie = 1080, codec = (string?)null, maxGrootteGb = (int?)null }))
                Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

            beste = await client.GetFromJsonAsync<JsonElement>("/api/spots/beste?groep=" + Uri.EscapeDataString("dune|2021"));
            Assert.That(beste.GetProperty("messageId").GetString(), Is.EqualTo("1@s"));
            using var geen = await client.GetAsync("/api/spots/beste?groep=bestaat-niet");
            Assert.That(geen.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
        }
    }

    [Test]
    public async Task Alternatief_BesteAndereVersieDiePast()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzbs-alt-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var index = new SpotIndex(map);
            await index.BewaarAsync("free.pt", 10, [
                new SpotKop("groot@s", "Dune 2021 2160p", "", "p", 0, ["a9"], 60 * Gb, DateTimeOffset.UtcNow, 7, true, "S"),
                new SpotKop("mid@s", "Dune 2021 1080p", "", "p", 0, ["a9"], 10 * Gb, DateTimeOffset.UtcNow, 7, true, "S"),
                new SpotKop("klein@s", "Dune 2021 720p", "", "p", 0, ["a9"], 3 * Gb, DateTimeOffset.UtcNow, 7, true, "S"),
            ], []);
            await index.ZetNzbSpotAsync("nzb-groot", "groot@s");

            Assert.Multiple(() =>
            {
                Assert.That(ReleaseKeuze.Alternatief(index, "nzb-groot", new ReleaseVoorkeur(), 30 * Gb, 2.2)!.MessageId, Is.EqualTo("mid@s"));
                Assert.That(ReleaseKeuze.Alternatief(index, "nzb-groot", new ReleaseVoorkeur(), 10 * Gb, 2.2)!.MessageId, Is.EqualTo("klein@s"));
                Assert.That(ReleaseKeuze.Alternatief(index, "nzb-groot", new ReleaseVoorkeur(), 1 * Gb, 2.2), Is.Null, "niets past");
                Assert.That(ReleaseKeuze.Alternatief(index, "los-nzb", new ReleaseVoorkeur(), 30 * Gb, 2.2), Is.Null, "niet uit een spot");
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
        }
    }
}
