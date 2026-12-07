extern alias jelly;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using NZBstreamer.Streamer;

namespace NZBstreamer.Tests;

public sealed class JellyStreamerTests
{
    [Test]
    public async Task TestEnVerversen_GebruikenSleutelEnRoutes()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        await using var fake = builder.Build();
        var refreshes = 0;
        fake.MapGet("/Users", (HttpRequest request) => request.Headers["X-Emby-Token"] == "geheim" ? Results.Ok() : Results.Unauthorized());
        fake.MapPost("/Library/Refresh", (HttpRequest request) =>
        {
            if (request.Headers["X-Emby-Token"] != "geheim") return Results.Unauthorized();
            Interlocked.Increment(ref refreshes);
            return Results.NoContent();
        });
        await fake.StartAsync();
        try
        {
            var speler = new jelly::JellyfinSpeler();
            var instellingen = new StreamerInstellingen(new Dictionary<string, string>
            {
                ["jellyfinAdres"] = $"http://127.0.0.1:{port}", ["apiSleutel"] = "geheim"
            });
            await speler.TestAsync(instellingen, CancellationToken.None);
            await speler.VernieuwAsync(instellingen, CancellationToken.None);
            Assert.That(refreshes, Is.EqualTo(1));
            Assert.ThrowsAsync<InvalidOperationException>(() => speler.TestAsync(instellingen with
            {
                Waarden = new Dictionary<string, string> { ["jellyfinAdres"] = "javascript:alert(1)", ["apiSleutel"] = "geheim" }
            }, CancellationToken.None));
            Assert.ThrowsAsync<InvalidOperationException>(() => speler.TestAsync(instellingen with
            {
                Waarden = new Dictionary<string, string> { ["jellyfinAdres"] = $"http://127.0.0.1:{port}" }
            }, CancellationToken.None));
            Assert.ThrowsAsync<HttpRequestException>(() => speler.TestAsync(instellingen with
            {
                Waarden = new Dictionary<string, string> { ["jellyfinAdres"] = $"http://127.0.0.1:{port}", ["apiSleutel"] = "verkeerd" }
            }, CancellationToken.None));
        }
        finally { await fake.StopAsync(); }
    }
}
