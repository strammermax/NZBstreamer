using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace NZBstreamer.Tests;

public sealed class BoekenlezerPluginRouteTests
{
    [Test]
    public async Task PluginInventariseertEenGedownloadCbrViaDeKernApi()
    {
        const string id = "0123456789abcdef";
        const string token = "boeken-test-token";
        var archive = File.ReadAllBytes(Path.Combine(RepoRoot(), "tests", "NZBstreamer.Tests", "testdata", "rar", "r4-single.rar"));
        var (kern, kernUrl) = await StartApiAsync(app =>
        {
            app.MapGet("/api/kern/download/{nzbId}", (string nzbId, HttpRequest req) => Auth(req) && nzbId == id ? Results.Json(new { fase = "klaar", procent = 100 }) : Results.Unauthorized());
            app.MapGet("/api/kern/download/{nzbId}/bestanden", (string nzbId, HttpRequest req) => Auth(req) && nzbId == id ? Results.Json(new[] { new { naam = "Strip.cbr", grootte = (long)archive.Length, nr = 0 } }) : Results.Unauthorized());
            app.MapGet("/api/kern/download/{nzbId}/bestand/{nr:int}", (string nzbId, int nr, HttpRequest req) => Auth(req) && nzbId == id && nr == 0 ? Results.Bytes(archive, "application/octet-stream") : Results.Unauthorized());

            bool Auth(HttpRequest req) => req.Headers["X-Plugin-Token"] == token;
        });
        var data = Directory.CreateTempSubdirectory("boeken-plugin-").FullName;
        var port = Port();
        var dll = Path.Combine(RepoRoot(), "src", "Plugins", "Boekenlezer", "bin", Configuratie, "net10.0", "boekenlezer.dll");
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                Environment = { ["NZBSTREAMER_PLUGIN"] = "boekenlezer", ["NZBSTREAMER_POORT"] = port.ToString(), ["NZBSTREAMER_URL"] = kernUrl, ["NZBSTREAMER_TOKEN"] = token, ["NZBSTREAMER_DATA"] = data }
            }
        };
        process.StartInfo.ArgumentList.Add(dll);
        process.Start();
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            using var health = await WachtOpHealthAsync(client);
            Assert.That(health.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var antwoord = await client.GetFromJsonAsync<JsonElement>($"/boeken/{id}");
            var boek = antwoord.GetProperty("boeken").EnumerateArray().Single();
            Assert.Multiple(() =>
            {
                Assert.That(boek.GetProperty("soort").GetString(), Is.EqualTo("cbr"));
                Assert.That(boek.GetProperty("naam").GetString(), Is.EqualTo("Strip.cbr"));
                Assert.That(boek.GetProperty("bytes").GetInt64(), Is.EqualTo(archive.LongLength));
                Assert.That(boek.GetProperty("paginas").GetInt32(), Is.Zero);
            });
            using var ontbrekendePagina = await client.GetAsync($"/boek/{id}/0/pagina/0");
            Assert.That(ontbrekendePagina.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
        finally
        {
            if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(); }
            Assert.That((await stdout) + await stderr, Does.Not.Contain(token));
            await kern.DisposeAsync();
            for (var i = 0; i < 10; i++) try { Directory.Delete(data, true); break; } catch (IOException) { await Task.Delay(100); }
        }
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "NZBstreamer.slnx"))) d = d.Parent;
        return d!.FullName;
    }

    private static string Configuratie => new DirectoryInfo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)).Parent!.Name;

    private static async Task<(WebApplication App, string Url)> StartApiAsync(Action<WebApplication> routes)
    {
        var b = WebApplication.CreateSlimBuilder(); b.WebHost.UseUrls("http://127.0.0.1:0");
        var app = b.Build(); routes(app); await app.StartAsync();
        return (app, app.Urls.Single());
    }

    private static async Task<HttpResponseMessage> WachtOpHealthAsync(HttpClient client)
    {
        for (var i = 0; i < 80; i++)
        {
            try { var response = await client.GetAsync("/health"); if (response.StatusCode == HttpStatusCode.OK) return response; response.Dispose(); }
            catch (HttpRequestException) { }
            await Task.Delay(100);
        }
        throw new TimeoutException("Boekenplugin startte niet.");
    }

    private static int Port()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); listener.Start(); return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
