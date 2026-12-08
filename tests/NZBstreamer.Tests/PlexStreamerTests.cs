extern alias plex;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using NZBstreamer.Streamer;

namespace NZBstreamer.Tests;

public sealed class PlexStreamerTests
{
    private string data = "", source = "";

    [SetUp]
    public void Maak()
    {
        data = Directory.CreateTempSubdirectory("plex-data").FullName;
        source = Directory.CreateTempSubdirectory("plex-source").FullName;
    }

    [TearDown]
    public void Ruim()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var path in new[] { data, source }) try { Directory.Delete(path, true); } catch (IOException) { }
    }

    [Test]
    public async Task ToontAlleenDirectStreambareFilms_EnLeestBlokkenUitCache()
    {
        var folder = Path.Combine(source, "Films", "Film (2024)");
        Directory.CreateDirectory(folder);
        var strm = Path.Combine(folder, "Film (2024).strm");
        await File.WriteAllTextAsync(strm, "http://server/api/stream/abcdef0123456789?sleutel=topgeheim\n");
        await File.WriteAllTextAsync(Path.Combine(folder, "poster.jpg"), "plaatje");
        await File.WriteAllTextAsync(Path.Combine(folder, "film.srt"), "ondertiteling");
        var packed = Path.Combine(source, "Films", "Ingepakt", "Ingepakt.strm");
        Directory.CreateDirectory(Path.GetDirectoryName(packed)!);
        await File.WriteAllTextAsync(packed, "http://server/api/stream/0123456789abcdef");
        var foreign = Path.Combine(source, "Films", "Vreemd", "Vreemd.strm");
        Directory.CreateDirectory(Path.GetDirectoryName(foreign)!);
        await File.WriteAllTextAsync(foreign, "http://ander-adres/api/stream/1111111111111111");
        var handler = new BereikHandler();
        using var http = new HttpClient(handler);
        var map = new plex::NZBstreamer.Plugins.PlexStreamer.PlexVirtueleMap(http, source);
        await map.VernieuwAsync([
            new StreamerItem("abcdef0123456789", "Film", "Films/Film (2024)/Film (2024).strm", DateTimeOffset.UtcNow, null, false),
            new StreamerItem("0123456789abcdef", "Ingepakt", "Films/Ingepakt/Ingepakt.strm", DateTimeOffset.UtcNow, null, false),
            new StreamerItem("1111111111111111", "Vreemd", "Films/Vreemd/Vreemd.strm", DateTimeOffset.UtcNow, null, false)
        ], source, "http://server", CancellationToken.None);

        var video = map.Bestanden.Values.Single(x => x.Video);
        Assert.That(video.Pad, Is.EqualTo("Film (2024)/Film (2024).mkv"));
        Assert.That(video.Grootte, Is.EqualTo(12));
        Assert.That(map.Bestand("Ingepakt/Ingepakt.mkv"), Is.Null);
        Assert.That(map.Bestand("Vreemd/Vreemd.mkv"), Is.Null);
        Assert.That(map.Bestand("Film (2024)/poster.jpg")!.Video, Is.False);
        Assert.That(await map.LeesAsync("Film (2024)/poster.jpg", 0, 7), Is.EqualTo(System.Text.Encoding.UTF8.GetBytes("plaatje")));
        Assert.That(await map.LeesAsync(video.Pad, 2, 4), Is.EqualTo(new byte[] { 2, 3, 4, 5 }));
        Assert.That(await map.LeesAsync(video.Pad, 2, 4), Is.EqualTo(new byte[] { 2, 3, 4, 5 }));
        Assert.That(handler.RangeReads, Is.EqualTo(1));
    }

    [Test]
    public async Task WeigertPadBuitenBronmap()
    {
        var map = new plex::NZBstreamer.Plugins.PlexStreamer.PlexVirtueleMap(new HttpClient(new BereikHandler()), source);
        Assert.Throws<InvalidOperationException>(() => map.PadBinnenBron(Path.Combine(source, "..", "buiten.strm")));
    }

    [Test]
    public async Task PlexTestEnVerversen_VereisenGeldigAdresEnToken()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var builder = WebApplication.CreateSlimBuilder(); builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        await using var fake = builder.Build();
        var refreshes = 0;
        var refreshCode = 200;
        fake.MapGet("/identity", (HttpRequest req) => req.Query["X-Plex-Token"] == "geheim" ? Results.Ok() : Results.Unauthorized());
        fake.MapGet("/library/sections/42/refresh", (HttpRequest req) =>
        {
            if (req.Query["X-Plex-Token"] != "geheim") return Results.Unauthorized();
            Interlocked.Increment(ref refreshes); return Results.StatusCode(refreshCode);
        });
        await fake.StartAsync();
        try
        {
            using var http = new HttpClient();
            var speler = new plex::NZBstreamer.Plugins.PlexStreamer.PlexSpeler(http, new StreamerOpslag(data), new plex::NZBstreamer.Plugins.PlexStreamer.PlexVirtueleMap(http, source));
            var instellingen = new StreamerInstellingen(new Dictionary<string, string>
            {
                ["plexAdres"] = $"http://127.0.0.1:{port}", ["plexToken"] = "geheim", ["plexOnderdeel"] = "42", ["map"] = source
            });
            await speler.TestAsync(instellingen, CancellationToken.None);
            await speler.VernieuwAsync(instellingen, CancellationToken.None);
            Assert.That(refreshes, Is.EqualTo(1));
            refreshCode = 404;
            Assert.ThrowsAsync<InvalidOperationException>(() => speler.VernieuwAsync(instellingen, CancellationToken.None));
            Assert.ThrowsAsync<HttpRequestException>(() => speler.TestAsync(instellingen with
            { Waarden = new Dictionary<string, string> { ["plexAdres"] = $"http://127.0.0.1:{port}", ["plexToken"] = "fout" } }, CancellationToken.None));
            Assert.ThrowsAsync<InvalidOperationException>(() => speler.TestAsync(instellingen with
            { Waarden = new Dictionary<string, string> { ["plexAdres"] = "ftp://plex", ["plexToken"] = "geheim" } }, CancellationToken.None));
        }
        finally { await fake.StopAsync(); }
    }

    private sealed class BereikHandler : HttpMessageHandler
    {
        public int RangeReads { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Head)
            {
                var response = new HttpResponseMessage(request.RequestUri!.AbsolutePath.Contains("0123456789abcdef") ? HttpStatusCode.Conflict : HttpStatusCode.OK);
                response.Content = new ByteArrayContent([]);
                if (response.IsSuccessStatusCode) { response.Content.Headers.ContentLength = 12; response.Content.Headers.ContentType = new MediaTypeHeaderValue("video/x-matroska"); }
                return Task.FromResult(response);
            }
            RangeReads++;
            var range = request.Headers.Range!.Ranges.Single();
            var start = (int)range.From!.Value; var end = (int)range.To!.Value;
            var body = Enumerable.Range(start, end - start + 1).Select(x => (byte)x).ToArray();
            var result = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(body) };
            result.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, 12);
            return Task.FromResult(result);
        }
    }
}
