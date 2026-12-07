extern alias emby;
extern alias kodi;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using NZBstreamer.Streamer;

namespace NZBstreamer.Tests;

public sealed class EmbyKodiStreamerTests
{
    [Test]
    public async Task EmbyTestEnVerversing_GebruikenApiSleutel()
    {
        var (fake, root) = await StartFakeAsync();
        try
        {
            var speler = new emby::EmbySpeler();
            var settings = new StreamerInstellingen(new Dictionary<string, string> { ["embyAdres"] = root, ["apiSleutel"] = "geheim" });
            await speler.TestAsync(settings, CancellationToken.None);
            await speler.VernieuwAsync(settings, CancellationToken.None);
            Assert.ThrowsAsync<HttpRequestException>(() => speler.TestAsync(settings with { Waarden = new Dictionary<string, string> { ["embyAdres"] = root, ["apiSleutel"] = "fout" } }, CancellationToken.None));
            Assert.ThrowsAsync<InvalidOperationException>(() => speler.TestAsync(settings with { Waarden = new Dictionary<string, string> { ["embyAdres"] = "file:///x", ["apiSleutel"] = "geheim" } }, CancellationToken.None));
        }
        finally { await fake.StopAsync(); await fake.DisposeAsync(); }
    }

    [Test]
    public async Task KodiTestEnScan_GebruikenJsonRpcEnAuthenticatie()
    {
        var scans = 0;
        var (fake, root) = await StartFakeAsync(app => app.MapPost("/jsonrpc", async (HttpRequest request) =>
        {
            Assert.That(request.Headers.Authorization.ToString(), Is.EqualTo("Basic dXNlcjp3YWNo"));
            using var body = await JsonDocument.ParseAsync(request.Body);
            var method = body.RootElement.GetProperty("method").GetString();
            if (method == "VideoLibrary.Scan") Interlocked.Increment(ref scans);
            return Results.Json(new { jsonrpc = "2.0", result = "OK", id = 1 });
        }));
        try
        {
            var speler = new kodi::KodiSpeler();
            var settings = new StreamerInstellingen(new Dictionary<string, string> { ["kodiAdres"] = root, ["gebruikersnaam"] = "user", ["wachtwoord"] = "wach" });
            await speler.TestAsync(settings, CancellationToken.None);
            await speler.VernieuwAsync(settings, CancellationToken.None);
            Assert.That(scans, Is.EqualTo(1));
            Assert.ThrowsAsync<InvalidOperationException>(() => speler.TestAsync(settings with { Waarden = new Dictionary<string, string> { ["kodiAdres"] = "ftp://kodi" } }, CancellationToken.None));
        }
        finally { await fake.StopAsync(); await fake.DisposeAsync(); }
    }

    private static async Task<(WebApplication App, string Root)> StartFakeAsync(Action<WebApplication>? configure = null)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        var app = builder.Build();
        app.MapGet("/Users", (HttpRequest request) => request.Query["api_key"] == "geheim" ? Results.Ok() : Results.Unauthorized());
        app.MapPost("/Library/Refresh", (HttpRequest request) => request.Query["api_key"] == "geheim" ? Results.NoContent() : Results.Unauthorized());
        configure?.Invoke(app);
        await app.StartAsync();
        return (app, $"http://127.0.0.1:{port}");
    }
}
