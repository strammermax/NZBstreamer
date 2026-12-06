using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

/// <summary>2.8: periode groter gezet → het ontbrekende oudere stuk wordt opgehaald, nieuwste blok eerst.</summary>
public class SpotTerugTests
{
    /// <summary>Groep met artikelen 1..20000, één per minuut, eindigend nu. Onthoudt welke stukken gevraagd zijn.</summary>
    private sealed class NepBron : IOverzichtBron
    {
        public const long Hoog = 20_000;
        public List<(long Van, long Tot)> Gevraagd { get; } = [];
        private static readonly DateTimeOffset Nu = DateTimeOffset.UtcNow;
        public static DateTimeOffset DatumVan(long n) => Nu.AddMinutes(n - Hoog);

        public Task<(long Laag, long Hoog)> GroepAsync(string groep, CancellationToken ct = default) => Task.FromResult((1L, Hoog));
        public Task<List<string>> HaalKopAsync(string messageId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<OverzichtRegel>> OverzichtAsync(string groep, long van, long tot, CancellationToken ct = default)
        {
            if (tot - van > 100) Gevraagd.Add((van, tot));                     // kleine stukjes = binair zoeken
            var uit = new List<OverzichtRegel>();
            for (var n = van; n <= tot; n++) uit.Add(new OverzichtRegel(n, "geen spot", "x <y@z>", DatumVan(n).ToString("r"), $"<{n}@t>"));
            return Task.FromResult(uit);
        }
    }

    [Test]
    public async Task PeriodeGroter_HaaltOuderStukNieuwsteEerst()
    {
        var map = Directory.CreateTempSubdirectory("terug").FullName;
        try
        {
            using (var index = new SpotIndex(map))
            {
                // Eerder opgehaald: 15000..20000.
                await index.BewaarAsync("free.pt", NepBron.Hoog, [], []);
                await index.ZetEersteAsync("free.pt", 15_000);
                var bron = new NepBron();
                var dagen = 7;                                            // 7 dagen ≈ 10080 artikelen terug → vanaf ~9920
                var sync = new SpotSync(index, () => bron, blok: 2_000, reactieGroep: null, periode: () => (true, dagen));
                await sync.RondeAsync();

                Assert.That(bron.Gevraagd, Is.Not.Empty);
                Assert.Multiple(() =>
                {
                    Assert.That(bron.Gevraagd[0].Tot, Is.EqualTo(14_999), "nieuwste oude blok eerst");
                    Assert.That(bron.Gevraagd.Select(g => g.Van), Is.Ordered.Descending);
                    Assert.That(index.Eerste("free.pt"), Is.InRange(8_900, 9_930));
                    Assert.That(index.Laatste("free.pt"), Is.EqualTo(NepBron.Hoog), "laatste zakt niet");
                });

                // Volgende ronde: er valt niets meer terug te halen.
                bron.Gevraagd.Clear();
                await sync.RondeAsync();
                Assert.That(bron.Gevraagd, Is.Empty);
            }
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(map, true); }
    }

    [Test]
    public async Task EersteKeer_OnthoudtBegin()
    {
        var map = Directory.CreateTempSubdirectory("terug").FullName;
        try
        {
            using var index = new SpotIndex(map);
            var sync = new SpotSync(index, () => new NepBron(), blok: 5_000, reactieGroep: null, periode: () => (true, 3));
            await sync.RondeAsync();
            Assert.That(index.Eerste("free.pt"), Is.InRange(NepBron.Hoog - 3 * 1440 - 1000, NepBron.Hoog - 3 * 1440));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(map, true); }
    }
}
