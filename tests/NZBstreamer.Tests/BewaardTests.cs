using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class BewaardTests
{
    private static SpotKop Kop(string id, string titel, int dagenOud)
        => new(id, titel, "", "Piet", 0, ["a9"], 10, DateTimeOffset.UtcNow.AddDays(-dagenOud), 7, true, "S");

    [Test]
    public async Task BewarenFilterenEnVerwijderen()
    {
        var map = Directory.CreateTempSubdirectory("bewaard").FullName;
        using (var index = new SpotIndex(map))
        {
            await index.BewaarAsync("free.pt", 10, [Kop("a@s", "Film 2005 1080p", 1), Kop("b@s", "Film 2005 720p", 2), Kop("c@s", "Ander 2008", 3)], []);
            await index.ZetBewaardAsync("b@s", true);
            await index.ZetBewaardAsync("b@s", true);
            await index.ZetBewaardAsync("c@s", true);
            Assert.Multiple(() =>
            {
                Assert.That(index.Bewaard(), Is.EquivalentTo(new[] { "b@s", "c@s" }));
                Assert.That(index.Zoek(new SpotZoekVraag(Bewaard: true)).Spots.Select(s => s.MessageId), Is.EqualTo(new[] { "b@s", "c@s" }));
                // Gegroepeerd: de bewaarde (oudere) versie blijft zichtbaar.
                Assert.That(index.Zoek(new SpotZoekVraag(Bewaard: true, Gegroepeerd: true)).Spots.Select(s => s.MessageId), Is.EqualTo(new[] { "b@s", "c@s" }));
                Assert.That(index.Zoek(new SpotZoekVraag()).Totaal, Is.EqualTo(3));
            });
            await index.ZetBewaardAsync("b@s", false);
            Assert.That(index.Bewaard(), Is.EqualTo(new[] { "c@s" }));
        }
        Directory.Delete(map, true);
    }
}
