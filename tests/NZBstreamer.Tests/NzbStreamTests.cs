using System.Collections.Concurrent;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Streamen;

namespace NZBstreamer.Tests;

public class NzbStreamTests
{
    /// <summary>Artikelbron in het geheugen: telt hoe vaak elk artikel is opgehaald.</summary>
    private sealed class NepBron : IArtikelBron
    {
        public ConcurrentDictionary<string, byte[]> Artikelen { get; } = new();
        public ConcurrentDictionary<string, int> Gehaald { get; } = new();
        public Task<byte[]> HaalBodyAsync(string id, CancellationToken ct = default)
        {
            Gehaald.AddOrUpdate(id, 1, (_, n) => n + 1);
            return Artikelen.TryGetValue(id, out var a) ? Task.FromResult(a) : Task.FromException<byte[]>(new ArtikelNietGevonden(id));
        }
    }

    private static (NzbBestand, NepBron, byte[]) Maak(int grootte, int deel, int[]? weglaten = null)
    {
        var data = new byte[grootte];
        new Random(grootte).NextBytes(data);
        var bron = new NepBron();
        var segmenten = new List<NzbSegment>();
        for (int nr = 1, begin = 0; begin < grootte; nr++, begin += deel)
        {
            var stuk = data.AsSpan(begin, Math.Min(deel, grootte - begin)).ToArray();
            var id = $"s{nr}@test";
            segmenten.Add(new NzbSegment(nr, stuk.Length, id));
            if (weglaten?.Contains(nr) != true)
                bron.Artikelen[id] = YencDecoderTests.Encodeer(stuk, "film.mkv", deel: nr, begin: begin + 1, totaal: grootte);
        }
        var bestand = new NzbBestand("\"film.mkv\"", "p", DateTimeOffset.UnixEpoch, ["a.b"], segmenten, "film.mkv", grootte, []);
        return (bestand, bron, data);
    }

    [Test]
    public async Task HeleBestand_LeestIdentiek()
    {
        var (b, bron, data) = Maak(100_000, 7_000);
        await using var s = await NzbStream.OpenAsync(b, bron);
        var uit = new MemoryStream();
        await s.CopyToAsync(uit, 3_333);
        Assert.Multiple(() =>
        {
            Assert.That(s.Length, Is.EqualTo(data.Length));
            Assert.That(uit.ToArray(), Is.EqualTo(data));
        });
    }

    [TestCase(0)]
    [TestCase(6_999)]
    [TestCase(7_000)]
    [TestCase(55_555)]
    [TestCase(99_990)]
    public async Task Zoeken_LeestVanafJuistePositie(long waar)
    {
        var (b, bron, data) = Maak(100_000, 7_000);
        await using var s = await NzbStream.OpenAsync(b, bron, vooruit: 0);
        s.Seek(waar, SeekOrigin.Begin);
        var buf = new byte[10];
        var n = await s.ReadAsync(buf);
        Assert.That(buf.AsSpan(0, n).SequenceEqual(data.AsSpan((int)waar, n)), Is.True);
    }

    [Test]
    public async Task Zoeken_HaaltAlleenNodigeSegmentenOp()
    {
        var (b, bron, _) = Maak(700_000, 7_000);
        await using var s = await NzbStream.OpenAsync(b, bron, vooruit: 0);
        s.Position = 500_000;
        _ = await s.ReadAsync(new byte[100]);
        Assert.That(bron.Gehaald.Keys.Order(), Is.EqualTo(new[] { "s1@test", "s72@test" }));
    }

    [Test]
    public async Task VooruitLaden_HaaltVolgendeSegmentenAlOp()
    {
        var (b, bron, _) = Maak(1_000_000, 7_000);
        await using var s = await NzbStream.OpenAsync(b, bron, vooruit: 3);
        var buf = new byte[4096];
        while (s.Position < NzbStream.DoorlopendVoorVooruit + 10_000) _ = await s.ReadAsync(buf);
        var nu = (int)(s.Position / 7_000) + 1;
        await Task.Delay(200);
        Assert.That(bron.Gehaald.Keys, Is.SupersetOf(Enumerable.Range(nu + 1, 2).Select(i => $"s{i}@test")));
    }

    [Test]
    public async Task LosseKleineLezingen_LadenNietVooruit()
    {
        var (b, bron, _) = Maak(1_000_000, 7_000);
        await using var s = await NzbStream.OpenAsync(b, bron, vooruit: 8);
        _ = await s.ReadAsync(new byte[20]);
        s.Position = 500_000;
        _ = await s.ReadAsync(new byte[20]);
        await Task.Delay(200);
        Assert.That(bron.Gehaald.Count, Is.EqualTo(2));
    }

    [Test]
    public async Task OntbrekendArtikel_GeeftIOException()
    {
        var (b, bron, _) = Maak(50_000, 7_000, weglaten: [3]);
        await using var s = await NzbStream.OpenAsync(b, bron, vooruit: 0);
        s.Position = 15_000;
        Assert.ThrowsAsync<IOException>(async () => _ = await s.ReadAsync(new byte[10]));
    }

    [Test]
    public async Task VoorbijHetEinde_GeeftNul()
    {
        var (b, bron, _) = Maak(10_000, 7_000);
        await using var s = await NzbStream.OpenAsync(b, bron);
        s.Position = 10_000;
        Assert.That(await s.ReadAsync(new byte[10]), Is.EqualTo(0));
    }
}
