using NZBstreamer.Core.Controle;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;

namespace NZBstreamer.Tests;

public class BeschikbaarheidTests
{
    private string map = "";
    [SetUp] public void Maak() => map = Directory.CreateTempSubdirectory("controle").FullName;
    [TearDown] public void Ruim() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(map, true); } catch (IOException) { } }

    private static NzbDocument Nzb(params int[] segmentenPerBestand) => new(
        segmentenPerBestand.Select((n, b) => new NzbBestand($"b{b}", "p", DateTimeOffset.UtcNow, ["g"],
            Enumerable.Range(1, n).Select(i => new NzbSegment(i, 100, $"{b}.{i}@t")).ToList(), $"b{b}.rar", n * 100L, [])).ToList(),
        new Dictionary<string, string>());

    [TestCase(new[] { 5 }, 5)]                 // minder dan 20: alles
    [TestCase(new[] { 100 }, 20)]              // minimum 20
    [TestCase(new[] { 3000, 2000 }, 100)]      // 2%
    [TestCase(new[] { 50_000 }, 200)]          // maximum 200
    public void Steekproef_Grootte(int[] bestanden, int verwacht)
    {
        var p = Beschikbaarheid.Steekproef(Nzb(bestanden));
        Assert.That(p, Has.Count.EqualTo(verwacht));
        Assert.That(p.Select(s => s.MessageId), Is.Unique);
    }

    [Test]
    public void Steekproef_EersteEnLaatsteEnElkBestand()
    {
        var p = Beschikbaarheid.Steekproef(Nzb(500, 500, 500)).Select(s => s.MessageId).ToList();
        Assert.That(p, Does.Contain("0.1@t").And.Contain("2.500@t"));
        Assert.That(p.Select(id => id[0]).Distinct().Count(), Is.EqualTo(3));
    }

    private sealed class Bron(Func<string, bool> bestaat) : IArtikelBron
    {
        public Task<byte[]> HaalBodyAsync(string messageId, CancellationToken ct = default)
            => bestaat(messageId) ? Task.FromResult(Array.Empty<byte>()) : throw new ArtikelNietGevonden(messageId);
    }

    [Test]
    public async Task Controleer_TeltOntbrekendEnBewaart()
    {
        var c = new Beschikbaarheid(map);
        var u = await c.ControleerAsync("abc", Nzb(10, 10), new Bron(id => !id.StartsWith("1.")));
        Assert.Multiple(() =>
        {
            Assert.That(u.Getest, Is.EqualTo(20));
            Assert.That(u.Ontbrekend, Is.EqualTo(10));
            Assert.That(u.Compleet, Is.False);
            Assert.That(u.Percentage, Is.EqualTo(50));
            Assert.That(new Beschikbaarheid(map).Laatste("abc")!.Ontbrekend, Is.EqualTo(10));
            Assert.That(c.IsAanDeBeurt("abc", 7), Is.False);
            Assert.That(c.IsAanDeBeurt("anders", 7), Is.True);
        });
    }

    [Test]
    public async Task Pool_GebruiktStat()
    {
        await using var server = new NepNewsserver();
        server.Artikelen["0.1@t"] = [1, 2, 3];
        await using var pool = new NntpPool(new NntpInstellingen("127.0.0.1", server.Poort, false, null, null, 1));
        Assert.That(await pool.BestaatAsync("0.1@t"), Is.True);
        Assert.That(await pool.BestaatAsync("<weg@t>"), Is.False);
    }
}
