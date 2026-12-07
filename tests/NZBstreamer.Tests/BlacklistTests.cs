using System.Net;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class BlacklistTests
{
    private sealed class Nep : HttpMessageHandler
    {
        public string Tekst = "";
        public HttpStatusCode Status = HttpStatusCode.OK;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Tekst) });
    }

    private string map = "";
    private SpotIndex index = null!;

    private static SpotKop Kop(string id, string spotter) => new(id, "Titel " + id, "", "p", 0, ["a9"], 1, DateTimeOffset.UtcNow, 7, true, spotter);

    [SetUp]
    public async Task Maak()
    {
        map = Directory.CreateTempSubdirectory("zwart").FullName;
        index = new SpotIndex(map);
        await index.BewaarAsync("free.pt", 10, [Kop("a@s", "Goed1"), Kop("b@s", "Spam1"), Kop("c@s", "Spam2")], []);
    }

    [TearDown] public void Ruim() { index.Dispose(); Directory.Delete(map, true); }

    private string Ids() => string.Concat(index.Zoek(new SpotZoekVraag()).Spots.Select(s => s.MessageId[..1]).Order());

    [Test]
    public async Task VerbergtSpotters_FoutHoudtOudeLijst_LeegWist()
    {
        var nep = new Nep { Tekst = "\uFEFF# lijst\r\nSpam1\r\nSpam2 ; reden\r\n\r\n!!\r\n" };
        var lijst = new CentraleBlacklist(index, nep);
        Assert.That(await lijst.BijwerkenAsync("https://example.org/zwart.txt"), Is.EqualTo(2));
        Assert.That(Ids(), Is.EqualTo("a"));
        Assert.That(index.Zoek(new SpotZoekVraag(Gegroepeerd: true)).Totaal, Is.EqualTo(1));
        Assert.That(index.Blokkades(), Is.Empty, "eigen blokkades blijven los");

        nep.Tekst = "<html>fout</html>";
        Assert.ThrowsAsync<BlacklistFout>(() => lijst.BijwerkenAsync("https://example.org/zwart.txt"));
        nep.Tekst = ""; 
        Assert.ThrowsAsync<BlacklistFout>(() => lijst.BijwerkenAsync("https://example.org/zwart.txt"));
        nep.Status = HttpStatusCode.NotFound;
        Assert.ThrowsAsync<BlacklistFout>(() => lijst.BijwerkenAsync("https://example.org/zwart.txt"));
        Assert.ThrowsAsync<BlacklistFout>(() => lijst.BijwerkenAsync("file:///etc/passwd"));
        Assert.That(index.Zwartelijst().Aantal, Is.EqualTo(2));

        await index.ZetZwartelijstAsync([], "");
        Assert.That(Ids(), Is.EqualTo("abc"));
        Assert.That(index.Zwartelijst().Bijgewerkt, Is.Null);
    }
}
